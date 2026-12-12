import 'package:shared_preferences/shared_preferences.dart';

import '../domain/catalog.dart';

/// [SearchHistory] in `shared_preferences` (non-sensitive, 04 §5): key
/// [storageKey], at most [maxEntries], newest first, de-duplicated by the
/// trimmed text.
///
/// Session epoch: [clear] (logout) starts a new epoch before it removes the
/// key. [add] and [remove] capture the epoch before their async work and
/// drop their write when it changed meanwhile, so a change still in flight
/// during a logout can never re-create the cleared history.
final class PrefsSearchHistory implements SearchHistory {
  PrefsSearchHistory({Future<SharedPreferences> Function()? preferences})
    : _preferences = preferences ?? SharedPreferences.getInstance;

  static const storageKey = 'zebda.searchHistory';
  static const maxEntries = 10;

  final Future<SharedPreferences> Function() _preferences;

  /// Incremented by every [clear].
  int _epoch = 0;

  @override
  Future<List<String>> load() async {
    final prefs = await _preferences();
    return List.unmodifiable(prefs.getStringList(storageKey) ?? const []);
  }

  @override
  Future<List<String>> add(String query) async {
    final epoch = _epoch;
    final text = query.trim();
    final current = await load();
    if (text.isEmpty) {
      return current;
    }
    return _save(
      epoch,
      [text, ...current.where((q) => q != text)].take(maxEntries).toList(),
    );
  }

  @override
  Future<List<String>> remove(String query) async {
    final epoch = _epoch;
    final text = query.trim();
    return _save(epoch, (await load()).where((q) => q != text).toList());
  }

  @override
  Future<void> clear() async {
    _epoch++;
    final prefs = await _preferences();
    await prefs.remove(storageKey);
  }

  /// Writes [entries] unless a [clear] happened since [epoch] (then the
  /// history stays empty and the empty list is returned).
  Future<List<String>> _save(int epoch, List<String> entries) async {
    final prefs = await _preferences();
    if (epoch != _epoch) {
      return const [];
    }
    await prefs.setStringList(storageKey, entries);
    return List.unmodifiable(entries);
  }
}
