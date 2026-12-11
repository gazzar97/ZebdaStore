import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:mocktail/mocktail.dart';

/// Map-backed [FlutterSecureStorage] (only read/write/delete are used).
class FakeSecureStorage extends Mock implements FlutterSecureStorage {
  FakeSecureStorage([Map<String, String>? initial]) : values = {...?initial} {
    when(() => read(key: any(named: 'key')))
        .thenAnswer((i) async => values[i.namedArguments[#key] as String]);
    when(
      () => write(
        key: any(named: 'key'),
        value: any(named: 'value'),
      ),
    ).thenAnswer((i) async {
      final key = i.namedArguments[#key] as String;
      final value = i.namedArguments[#value] as String?;
      if (value == null) {
        values.remove(key);
      } else {
        values[key] = value;
      }
    });
    when(
      () => delete(key: any(named: 'key')),
    ).thenAnswer((i) async => values.remove(i.namedArguments[#key] as String));
  }

  final Map<String, String> values;
}
