import 'package:flutter_test/flutter_test.dart';
import 'package:segaio/services/chuniio_rs_updater.dart';

Map<String, dynamic> _asset(String name) => {
      'name': name,
      'browser_download_url': 'https://example.invalid/$name',
    };

void main() {
  group('ChuniioRsUpdater.pickAsset', () {
    final release = <String, dynamic>{
      'tag_name': 'v0.1.6',
      'assets': [
        _asset('chuniio-rs-chusan-linux-v0.1.6.zip'),
        _asset('chuniio-rs-chusan-v0.1.6.zip'),
        _asset('chuniio-rs-chuni-linux-v0.1.6.zip'),
        _asset('chuniio-rs-chuni-v0.1.6.zip'),
      ],
    };

    test('chusan 口味排除 linux 资产，选 windows zip', () {
      final picked =
          ChuniioRsUpdater.pickAsset(release, isChusan: true);
      expect(picked, isNotNull);
      expect(picked!.tag, 'v0.1.6');
      expect(picked.assetName, 'chuniio-rs-chusan-v0.1.6.zip');
      expect(picked.url,
          'https://example.invalid/chuniio-rs-chusan-v0.1.6.zip');
    });

    test('chuni 口味选对单文件 zip', () {
      final picked =
          ChuniioRsUpdater.pickAsset(release, isChusan: false);
      expect(picked, isNotNull);
      expect(picked!.assetName, 'chuniio-rs-chuni-v0.1.6.zip');
    });

    test('无命中返回 null', () {
      final noMatch = <String, dynamic>{
        'tag_name': 'v0.0.1',
        'assets': [
          _asset('chuniio-rs-chusan-linux-v0.0.1.zip'),
          _asset('something-else.zip'),
        ],
      };
      expect(
          ChuniioRsUpdater.pickAsset(noMatch, isChusan: true), isNull);
      expect(
          ChuniioRsUpdater.pickAsset(noMatch, isChusan: false), isNull);
      expect(
          ChuniioRsUpdater.pickAsset(
              <String, dynamic>{'tag_name': 'v0.0.1'}, isChusan: true),
          isNull);
    });
  });
}
