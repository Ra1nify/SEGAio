//! Launcher 原生支持：以 CREATE_NO_WINDOW 方式执行 cmd（隐藏黑窗口），
//! 并把 stdout/stderr 逐行通过 FFI 回调推给 Dart 侧显示日志。
//!
//! 支持多实例并行（ekt/sekito 双屏需要同时跑 terminal + satellite），
//! 每个实例有独立 id，回调携带 id 供 Dart 分发。
//!
//! 导出:
//! - `launcher_register_callbacks(on_line, on_exit)`
//! - `launcher_start(id, command, work_dir) -> i32`
//! - `launcher_stop(id) -> i32`

use std::collections::HashMap;
use std::ffi::{c_char, CStr, CString};
use std::io::{BufRead, BufReader, Read};
use std::os::windows::process::CommandExt;
use std::process::{Child, Command, Stdio};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Mutex, OnceLock};
use std::thread::{self, JoinHandle};
use std::time::Duration;

/// 创建进程时不分配控制台窗口（隐藏 cmd 黑窗口）
const CREATE_NO_WINDOW: u32 = 0x0800_0000;

type LineCallback = extern "C" fn(i32, *const c_char);
type ExitCallback = extern "C" fn(i32, i32);

static LINE_CB: Mutex<Option<LineCallback>> = Mutex::new(None);
static EXIT_CB: Mutex<Option<ExitCallback>> = Mutex::new(None);

struct LauncherState {
    child: Arc<Mutex<Child>>,
    threads: Vec<JoinHandle<()>>,
    stop_flag: Arc<AtomicBool>,
}

static RUNNING: OnceLock<Mutex<HashMap<i32, LauncherState>>> = OnceLock::new();

fn running_map() -> &'static Mutex<HashMap<i32, LauncherState>> {
    RUNNING.get_or_init(|| Mutex::new(HashMap::new()))
}

/// 注册 Dart 侧回调：逐行输出 + 进程退出（均携带实例 id）。
#[no_mangle]
pub extern "C" fn launcher_register_callbacks(
    on_line: Option<LineCallback>,
    on_exit: Option<ExitCallback>,
) {
    *LINE_CB.lock().unwrap() = on_line;
    *EXIT_CB.lock().unwrap() = on_exit;
}

/// 以隐藏窗口方式执行 `cmd.exe /c call <bat_path>`。
/// `id` 为实例标识；`bat_path` 为要执行的 .bat 文件完整路径；
/// `work_dir` 为工作目录（可为空）。
/// 返回 0 成功，-1 失败。
#[no_mangle]
pub extern "C" fn launcher_start(id: i32, bat_path: *const c_char, work_dir: *const c_char) -> i32 {
    if bat_path.is_null() {
        return -1;
    }
    let bat_str = match unsafe { CStr::from_ptr(bat_path).to_str() } {
        Ok(s) => s.to_owned(),
        Err(_) => return -1,
    };
    let dir_str = if work_dir.is_null() {
        String::new()
    } else {
        unsafe { CStr::from_ptr(work_dir).to_str() }
            .map(|s| s.to_owned())
            .unwrap_or_default()
    };

    // 同 id 已有实例则先停掉
    stop_one(id);

    // 用独立 args 让 std 正确处理路径中的空格（自动加引号），避免手工拼接被转义
    let mut cmd = Command::new("cmd.exe");
    cmd.args(["/c", "call", bat_str.as_str()])
        .creation_flags(CREATE_NO_WINDOW)
        .stdin(Stdio::null()) // pause 读到 EOF 立即继续
        .stdout(Stdio::piped())
        .stderr(Stdio::piped());
    if !dir_str.is_empty() {
        cmd.current_dir(&dir_str);
    }

    let mut child = match cmd.spawn() {
        Ok(c) => c,
        Err(_) => return -1,
    };

    let stdout = child.stdout.take().expect("stdout piped");
    let stderr = child.stderr.take().expect("stderr piped");
    let child = Arc::new(Mutex::new(child));
    let stop_flag = Arc::new(AtomicBool::new(false));

    let t_out = thread::spawn(move || pump_output(id, stdout));
    let t_err = thread::spawn(move || pump_output(id, stderr));

    let wait_child = child.clone();
    let wait_stop = stop_flag.clone();
    let t_wait = thread::spawn(move || {
        let mut exit_code: Option<i32> = None;
        while exit_code.is_none() {
            let mut c = match wait_child.lock() {
                Ok(g) => g,
                Err(_) => {
                    exit_code = Some(-1);
                    break;
                }
            };
            match c.try_wait() {
                Ok(Some(st)) => exit_code = Some(st.code().unwrap_or(-1)),
                Ok(None) => {}
                Err(_) => exit_code = Some(-1),
            }
            drop(c);
            if exit_code.is_none() {
                if wait_stop.load(Ordering::SeqCst) {
                    if let Ok(mut c) = wait_child.lock() {
                        let _ = c.kill();
                        let _ = c.wait();
                    }
                    exit_code = Some(-1);
                } else {
                    thread::sleep(Duration::from_millis(200));
                }
            }
        }
        let cb = *EXIT_CB.lock().unwrap();
        if let Some(cb) = cb {
            cb(id, exit_code.unwrap_or(-1));
        }
    });

    let mut guard = running_map().lock().unwrap();
    guard.insert(
        id,
        LauncherState {
            child,
            threads: vec![t_out, t_err, t_wait],
            stop_flag,
        },
    );
    0
}

/// 终止指定 id 的 cmd 进程。
#[no_mangle]
pub extern "C" fn launcher_stop(id: i32) -> i32 {
    stop_one(id);
    0
}

fn stop_one(id: i32) {
    let mut guard = running_map().lock().unwrap();
    if let Some(state) = guard.remove(&id) {
        state.stop_flag.store(true, Ordering::SeqCst);
        if let Ok(mut c) = state.child.lock() {
            let _ = c.kill();
            let _ = c.wait();
        }
        for t in state.threads {
            let _ = t.join();
        }
    }
}

/// 逐行读取管道并回调 Dart（cmd 输出为 ANSI 字节，用 lossy 转换避免 panic）
fn pump_output(id: i32, reader: impl Read) {
    let mut buf_reader = BufReader::new(reader);
    let mut buf: Vec<u8> = Vec::new();
    loop {
        buf.clear();
        let n = match buf_reader.read_until(b'\n', &mut buf) {
            Ok(n) => n,
            Err(_) => break,
        };
        if n == 0 {
            break;
        }
        let line = buf
            .strip_suffix(b"\r\n")
            .or_else(|| buf.strip_suffix(b"\n"))
            .unwrap_or(&buf[..]);
        if line.is_empty() {
            continue;
        }
        let s = String::from_utf8_lossy(line);
        let cb = *LINE_CB.lock().unwrap();
        if let Some(cb) = cb {
            if let Ok(c) = CString::new(s.as_bytes()) {
                // 故意泄漏给 Dart 侧，由 Dart 通过 rust_io_free_string 释放
                let ptr = c.into_raw();
                cb(id, ptr as *const c_char);
            }
        }
    }
}
