import '../../l10n/gen/app_localizations.dart';

/// The app's only money formatter (docs/13 §10, D-020): integer [piastres]
/// as `1,250.00 <currency>` — always two decimals, `.` decimal separator, `,`
/// thousands separator, Western digits, a leading `-` for negative amounts,
/// the currency text from `app_ar.arb` (`moneyAmount`).
///
/// A negative amount (discount lines, P3) is an LTR island: its signed
/// number is wrapped in U+2066 LRI … U+2069 PDI so the minus stays directly
/// before the digits inside RTL text. Widgets never add their own
/// `Directionality` for it; positive amounts are not wrapped.
///
/// Display only: integer arithmetic, no `double`, never used to compute a
/// price (the API decides every amount).
String formatMoney(int piastres, AppLocalizations l10n) =>
    l10n.moneyAmount(formatAmount(piastres));

/// U+2066 LEFT-TO-RIGHT ISOLATE.
const leftToRightIsolate = '\u2066';

/// U+2069 POP DIRECTIONAL ISOLATE.
const popDirectionalIsolate = '\u2069';

/// The numeric part of [formatMoney] (`1,250.00`; a negative amount as
/// LRI `-5.00` PDI), without the currency.
String formatAmount(int piastres) {
  final negative = piastres < 0;
  // Dart ints are 64-bit; `-piastres` only overflows for the minimum value,
  // which is far outside any amount the API can return.
  final magnitude = negative ? -piastres : piastres;
  final pounds = (magnitude ~/ 100).toString();
  final fraction = (magnitude % 100).toString().padLeft(2, '0');

  final grouped = StringBuffer();
  for (var i = 0; i < pounds.length; i++) {
    if (i > 0 && (pounds.length - i) % 3 == 0) {
      grouped.write(',');
    }
    grouped.write(pounds[i]);
  }
  final number = '$grouped.$fraction';
  return negative
      ? '$leftToRightIsolate-$number$popDirectionalIsolate'
      : number;
}
