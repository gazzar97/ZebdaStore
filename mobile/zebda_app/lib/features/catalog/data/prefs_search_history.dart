import 'package:shared_preferences/shared_preferences.dart';

import '../domain/catalog.dart';

/// [SearchHistory] in `shared_preferences` (non-sensitive, 04 §5): key
/// [storageKey], at most [maxEntries], newest first, de-duplicated by the
/// trimmed text.
final class PrefsSearchHistory implements SearchHistory {
  PrefsSearchHistory({Future<SharedPreferences> Function()? preferences})
    : _preferences = preferences ?? SharedPreferences.getInstance;

  static const storageKey = 'zebda.searchHistory';
  static const maxEntries = 10;

  final Future<SharedPreferences> Function() _preferences;

  @override
  Future<List<String>> load() async {
    final prefs = await _preferences();
    return List.unmodifiable(prefs.getStringList(storageKey) ?? const []);
  }

  @override
  Future<List<String>> add(String query) async {
    final text = query.trim();
    final current = await load();
    if (text.isEmpty) {
      return current;
    }
    return _save(
      [text, ...current.where((q) => q != text)].take(maxEntries).toList(),
    );
  }

  @override
  Future<List<String>> remove(String query) async {
    final text = query.trim();
    return _save((await load()).where((q) => q != text).toList());
  }

  @override
  Future<void> clear() async {
    final prefs = await _preferences();
    await prefs.remove(storageKey);
  }

  Future<List<String>> _save(List<String> entries) async {
    final prefs = await _preferences();
    await prefs.setStringList(storageKey, entries);
    return List.unmodifiable(entries);
  }
}
