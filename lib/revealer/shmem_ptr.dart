class ShmemPtr {
  // chuniio-rs: INPUT_SHMEM_OS_ID = "fcfe5b1100568d65af167d81acbed71d"
  // (F:\CODEX\chuniio-rs\src\lib.rs:123), passed via ShmemConf.os_id and
  // used verbatim as the CreateFileMapping name in vendor/shared_memory
  // windows.rs (no "Global\" prefix).
  static const Map<String, Map<String, String>> table = {
    'Chusan': {
      'Rustnithm': 'RustnithmSharedMemory',
      'LaveritaV2': 'fcfe5b1100568d65af167d81acbed71d',
      'LaveritaV3': 'fcfe5b1100568d65af167d81acbed71d',
      'TasollerV1': 'fcfe5b1100568d65af167d81acbed71d',
      'TasollerV2': 'fcfe5b1100568d65af167d81acbed71d',
      'TasollerPlus': 'fcfe5b1100568d65af167d81acbed71d',
      'Yubideck': r'Global\yubideck_shmem_id',
    },
    'Mu3': {
      'Yuangeki': r'Global\mu3_generic_id',
      'Ontroller': r'Global\mu3_generic_id',
      'Default': r'Global\mu3_generic_id',
    },
    'Mai2': {
      'ADX': r'Global\mai2_generic_id',
      'NDX': r'Global\mai2_generic_id',
      'Maitroller': r'Global\mai2_generic_id',
      'Default': r'Global\mai2_generic_id',
    },
  };

  static String get(String major, String minor) {
    return table[major]?[minor] ?? '';
  }
}
