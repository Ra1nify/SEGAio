import 'dart:ffi' as ffi;
import 'dart:convert';
import 'package:ffi/ffi.dart';
import 'package:flutter/foundation.dart';

typedef NativeCallback = ffi.Void Function(ffi.Pointer<Utf8> jsonResponse);
typedef _RustIoRegisterCallbackC = ffi.Void Function(
    ffi.Pointer<ffi.NativeFunction<NativeCallback>> cb,
    );
typedef _RustIoRegisterCallbackDart = void Function(
    ffi.Pointer<ffi.NativeFunction<NativeCallback>> cb,
    );
typedef _RustIoStartC = ffi.Int32 Function(ffi.Pointer<Utf8> configJson);
typedef _RustIoStartDart = int Function(ffi.Pointer<Utf8> configJson);
typedef _RustIoStopC = ffi.Int32 Function();
typedef _RustIoStopDart = int Function();
typedef _FreeC = ffi.Void Function(ffi.Pointer<Utf8> ptr);
typedef _FreeDart = void Function(ffi.Pointer<Utf8> ptr);

class RustIoFfi {
  RustIoFfi._internal() {
    _loadLibrary();
  }
  static final RustIoFfi instance = RustIoFfi._internal();

  bool _available = false;

  late ffi.DynamicLibrary _lib;
  late _RustIoRegisterCallbackDart _registerCallback;
  late _RustIoStartDart _start;
  late _RustIoStopDart _stop;
  late _FreeDart _freeString;

  ffi.NativeCallable<NativeCallback>? _currCallable;

  void _loadLibrary() {
    try {
      _lib = ffi.DynamicLibrary.open('rust_io.dll');

      _registerCallback = _lib
          .lookup<ffi.NativeFunction<_RustIoRegisterCallbackC>>(
          'rust_io_register_callback')
          .asFunction();

      _start = _lib
          .lookup<ffi.NativeFunction<_RustIoStartC>>('rust_io_start')
          .asFunction();

      _stop = _lib
          .lookup<ffi.NativeFunction<_RustIoStopC>>('rust_io_stop')
          .asFunction();

      _freeString = _lib
          .lookup<ffi.NativeFunction<_FreeC>>('rust_io_free_string')
          .asFunction();

      _available = true;
      debugPrint('[FFI] Native library loaded successfully.');
    } catch (e) {
      _available = false;
      debugPrint('[FFI] Failed to load native library: $e');
    }
  }

  int start(Map config, Function(Map data) onData) {
    if (!_available) return -1;
    _currCallable?.close();
    _currCallable = ffi.NativeCallable<NativeCallback>.listener((ffi.Pointer<Utf8> jsonPtr) {
      try {
        final jsonString = jsonPtr.toDartString();
        final Map<String, dynamic> data = jsonDecode(jsonString);
        onData(data);
      } catch (e) {
        debugPrint('[FFI] Callback Error: $e');
      } finally {
        _freeString(jsonPtr);
      }
    });

    _registerCallback(_currCallable!.nativeFunction);

    final configStr = jsonEncode(config);
    final ptr = configStr.toNativeUtf8();
    try {
      return _start(ptr);
    } finally {
      malloc.free(ptr);
    }
  }

  int stop() {
    if (!_available) return 0;
    final result = _stop();
    _currCallable?.close();
    _currCallable = null;
    return result;
  }
}
