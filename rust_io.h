/* rust_io.dll — Rust 原生桥接头文件
 * 导出符号与 native/src/lib.rs、native/src/launcher.rs 对应。
 */

#ifndef RUST_IO_H
#define RUST_IO_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

/* ── Revealer 共享内存轮询 ── */

typedef void (*callback_t)(const char*);

/* 注册回调（Dart 侧提供），调用一次 */
extern void rust_io_register_callback(callback_t cb);
/* 启动共享内存轮询，configPtr 为 JSON 字符串，返回 0 成功 / -1 失败 */
extern int32_t rust_io_start(const char* configPtr);
/* 停止轮询并回收线程 */
extern int32_t rust_io_stop(void);
/* 释放 Rust 分配、传给 Dart 的字符串 */
extern void rust_io_free_string(char* ptr);

/* ── Launcher 隐藏窗口进程启动 ── */

typedef void (*launcher_line_cb)(int32_t id, const char* line);
typedef void (*launcher_exit_cb)(int32_t id, int32_t code);

/* 注册 launcher 回调（行输出 + 进程退出，均携带实例 id） */
extern void launcher_register_callbacks(launcher_line_cb on_line, launcher_exit_cb on_exit);
/* 以 CREATE_NO_WINDOW 隐藏窗口执行 cmd /c call <bat_path>，返回 0 成功 / -1 失败 */
extern int32_t launcher_start(int32_t id, const char* batPath, const char* workDir);
/* 终止指定实例 */
extern int32_t launcher_stop(int32_t id);

#ifdef __cplusplus
}
#endif

#endif /* RUST_IO_H */
