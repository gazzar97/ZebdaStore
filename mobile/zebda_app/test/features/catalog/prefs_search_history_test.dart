import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:zebda_app/features/catalog/data/prefs_search_history.dart';

void main() {
  late PrefsSearchHistory history;

  setUp(() {
    SharedPreferences.setMockInitialValues({});
    history = PrefsSearchHistory();
  });

  Future<List<String>?> stored() async =>
      (await SharedPreferences.getInstance()).getStringList(
        'zebda.searchHistory',
      );

  test('empty at first', () async {
    expect(await history.load(), isEmpty);
  });

  test('add keeps newest first under zebda.searchHistory', () async {
    await history.add('جبنة');
    final list = await history.add('شاي');

    expect(list, ['شاي', 'جبنة']);
    expect(await stored(), ['شاي', 'جبنة']);
    expect(await PrefsSearchHistory().load(), ['شاي', 'جبنة']);
  });

  test('de-duplicates by trimmed text, moving it to the top', () async {
    await history.add('جبنة');
    await history.add('شاي');
    final list = await history.add('  جبنة ');

    expect(list, ['جبنة', 'شاي']);
  });

  test('blank queries are not saved', () async {
    expect(await history.add('   '), isEmpty);
    expect(await stored(), isNull);
  });

  test('keeps at most 10 entries', () async {
    for (var i = 1; i <= 12; i++) {
      await history.add('q$i');
    }

    final list = await history.load();
    expect(list, hasLength(PrefsSearchHistory.maxEntries));
    expect(list.first, 'q12');
    expect(list.last, 'q3');
  });

  test('remove and clear', () async {
    await history.add('a1');
    await history.add('b2');
    await history.add('c3');

    expect(await history.remove('b2'), ['c3', 'a1']);
    await history.clear();
    expect(await history.load(), isEmpty);
    expect(await stored(), isNull);
  });

  test('uses the injected preferences', () async {
    SharedPreferences.setMockInitialValues({
      'zebda.searchHistory': ['قديم'],
    });
    final injected = PrefsSearchHistory(
      preferences: SharedPreferences.getInstance,
    );

    expect(await injected.load(), ['قديم']);
  });
}
