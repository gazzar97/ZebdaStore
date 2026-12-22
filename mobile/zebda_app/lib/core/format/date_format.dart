import 'package:intl/date_symbol_data_local.dart';
import 'package:intl/intl.dart';
import 'package:timezone/data/latest_10y.dart' as tz_data;
import 'package:timezone/timezone.dart' as tz;

import '../../l10n/gen/app_localizations.dart';

/// The app's only date formatters (docs/13 §10, 04 §7, 07 v1.9): the API
/// sends UTC instants; the app shows them in Africa/Cairo time (Egypt has
/// daylight saving time, so a fixed offset is wrong), with Arabic month
/// names and Western digits. Display only.

/// Loads the time-zone database and the Arabic date symbols. Idempotent
/// and synchronous; `bootstrap.dart` calls it once at start-up, and the
/// formatters below call it on first use (tests, previews).
void initCairoDates() => _ready;

/// `Africa/Cairo`, resolved once (lazy top-level final).
final tz.Location _cairo = () {
  tz_data.initializeTimeZones();
  return tz.getLocation('Africa/Cairo');
}();

final bool _ready = () {
  // Installs the date symbols synchronously (the returned future is
  // already complete); keeps any locale data Flutter loaded before.
  initializeDateFormatting(_locale);
  return _cairo.name.isNotEmpty;
}();

const _locale = 'ar';

/// [utc] as a Cairo wall-clock time.
tz.TZDateTime toCairo(DateTime utc) {
  initCairoDates();
  return tz.TZDateTime.from(utc, _cairo);
}

DateFormat _format(String pattern) {
  initCairoDates();
  return DateFormat(pattern, _locale)..useNativeDigits = false;
}

/// M17 placed date: `d MMMM yyyy` in Cairo, e.g. "22 December 2026" with
/// the Arabic month name.
String formatCairoDate(DateTime utc) =>
    _format('d MMMM yyyy').format(toCairo(utc));

/// M18 timeline time: `d MMMM, HH:mm` in Cairo, e.g. "22 December, 14:05"
/// with the Arabic month name and the Arabic comma (U+060C).
String formatCairoDateTime(DateTime utc) =>
    _format('d MMMM\u060C HH:mm').format(toCairo(utc));

/// M21 relative time of [utc] at [nowUtc] (07 v1.9): `timeJustNow` under a
/// minute (also for a time slightly in the future), `timeMinutesAgo` under
/// an hour, `timeHoursAgo` under 24 hours, `timeYesterday` on the previous
/// Cairo day, else [formatCairoDate].
String formatRelativeCairo(
  DateTime utc,
  DateTime nowUtc,
  AppLocalizations l10n,
) {
  final age = nowUtc.difference(utc);
  if (age < const Duration(minutes: 1)) {
    return l10n.timeJustNow;
  }
  if (age < const Duration(hours: 1)) {
    return l10n.timeMinutesAgo(age.inMinutes);
  }
  if (age < const Duration(days: 1)) {
    return l10n.timeHoursAgo(age.inHours);
  }
  final then = toCairo(utc);
  final now = toCairo(nowUtc);
  // Calendar arithmetic on the Cairo date (normalised by DateTime).
  final yesterday = DateTime.utc(now.year, now.month, now.day - 1);
  if (then.year == yesterday.year &&
      then.month == yesterday.month &&
      then.day == yesterday.day) {
    return l10n.timeYesterday;
  }
  return formatCairoDate(utc);
}
