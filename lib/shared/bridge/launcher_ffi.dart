import 'dart:ffi' as ffi;
import 'package:ffi/ffi.dart';
import 'package:flutter/foundation.dart';

typedef _LineCbC = ffi.Void Function(ffi.Int32 id, ffi.Pointer<Utf8> line);
typedef _ExitCbC = ffi.Void Function(ffi.Int32 id, ffi.Int32 code);
typedef _RegisterC = ffi.Void Function(
  ffi.Pointer<ffi.NativeFunction<_LineCbC>> onLine,
  ffi.Pointer<ffi.NativeFunction<_ExitCbC>> onExit,
);
typedef _StartC = ffi.Int32 Function(
    ffi.Int32 id, ffi.Pointer<Utf8> command, ffi.Pointer<Utf8> workDir);
typedef _StopC = ffi.Int32 Function(ffi.Int32 id);
typedef _FreeC = ffi.Void Function(ffi.Pointer<Utf8> ptr);

/// Rust 原生 launcher 桥接：
/// 以 CREATE_NO_WINDOW 隐藏窗口执行 `cmd.exe /c <command>`（支持多实例并行，
/// ekt/sekito 双屏可同时跑 terminal + satellite），stdout/stderr 逐行经回调推回。
class LauncherFfi {
  LauncherFfi._internal() {
    _load();
  }
  static final LauncherFfi instance = LauncherFfi._internal();

  bool _available = false;

  late ffi.DynamicLibrary _lib;
  late ffi.Pointer<ffi.NativeFunction<_StartC>> _startFn;
  late ffi.Pointer<ffi.NativeFunction<_StopC>> _stopFn;
  late ffi.Pointer<ffi.NativeFunction<_FreeC>> _freeFn;
  late ffi.Pointer<ffi.NativeFunction<_RegisterC>> _registerFn;

  ffi.NativeCallable<_LineCbC>? _lineCallable;
  ffi.NativeCallable<_ExitCbC>? _exitCallable;
  final Map<int, void Function(String line)> _lineSinks = {};
  final Map<int, void Function(int code)> _exitSinks = {};
  int _nextId = 1;

  void _load() {
    try {
      _lib = ffi.DynamicLibrary.open('rust_io.dll');
      _registerFn = _lib.lookup<ffi.NativeFunction<_RegisterC>>('launcher_register_callbacks');
      _startFn = _lib.lookup<ffi.NativeFunction<_StartC>>('launcher_start');
      _stopFn = _lib.lookup<ffi.NativeFunction<_StopC>>('launcher_stop');
      _freeFn = _lib.lookup<ffi.NativeFunction<_FreeC>>('rust_io_free_string');
      _available = true;
      debugPrint('[FFI] Launcher native library loaded successfully.');
    } catch (e) {
      _available = false;
      debugPrint('[FFI] Failed to load launcher native library: $e');
    }
  }

  /// 启动隐藏窗口的 cmd 执行 [batPath]（`cmd /c call <batPath>`，stdin=nul）。
  /// 返回实例 id(>0) 或 0(失败)。
  int start(
    String batPath,
    String workDir, {
    required void Function(String line) onLine,
    required void Function(int code) onExit,
  }) {
    if (!_available) return 0;
    if (_lineCallable == null) {
      _lineCallable = ffi.NativeCallable<_LineCbC>.listener((int id, ffi.Pointer<Utf8> ptr) {
        try {
          final line = ptr.toDartString();
          _lineSinks[id]?.call(line);
        } catch (e) {
          debugPrint('[FFI] launcher line callback error: $e');
        } finally {
          _freeFn.asFunction<_FreeDart>()(ptr);
        }
      });
      _exitCallable = ffi.NativeCallable<_ExitCbC>.listener((int id, int code) {
        _exitSinks.remove(id)?.call(code);
      });
      _registerFn.asFunction<_RegisterDart>()(
        _lineCallable!.nativeFunction,
        _exitCallable!.nativeFunction,
      );
    }

    final id = _nextId++;
    _lineSinks[id] = onLine;
    _exitSinks[id] = onExit;

    final cmdPtr = batPath.toNativeUtf8();
    final dirPtr = workDir.toNativeUtf8();
    try {
      final rc = _startFn.asFunction<_StartDart>()(id, cmdPtr, dirPtr);
      if (rc != 0) {
        _lineSinks.remove(id);
        _exitSinks.remove(id);
        return 0;
      }
      return id;
    } finally {
      malloc.free(cmdPtr);
      malloc.free(dirPtr);
    }
  }

  /// 终止指定实例的 cmd 进程。
  void stop(int id) {
    if (!_available) return;
    _stopFn.asFunction<_StopDart>()(id);
    _lineSinks.remove(id);
    _exitSinks.remove(id);
  }

  void disposeAll() {
    if (!_available) return;
    for (final id in _lineSinks.keys.toList()) {
      _stopFn.asFunction<_StopDart>()(id);
    }
    _lineSinks.clear();
    _exitSinks.clear();
    _lineCallable?.close();
    _lineCallable = null;
    _exitCallable?.close();
    _exitCallable = null;
  }
}

typedef _RegisterDart = void Function(
  ffi.Pointer<ffi.NativeFunction<_LineCbC>> onLine,
  ffi.Pointer<ffi.NativeFunction<_ExitCbC>> onExit,
);
typedef _StartDart = int Function(
    int id, ffi.Pointer<Utf8> command, ffi.Pointer<Utf8> workDir);
typedef _StopDart = int Function(int id);
typedef _FreeDart = void Function(ffi.Pointer<Utf8> ptr);
