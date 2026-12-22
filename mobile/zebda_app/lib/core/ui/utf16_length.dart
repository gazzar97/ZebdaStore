import 'dart:math' as math;

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';

/// Text limits as the API counts them: .NET `string.Length`, i.e. UTF-16
/// code units, which is also Dart's `String.length` (an emoji usually
/// counts 2). Flutter's `TextField.maxLength` counts grapheme clusters
/// instead, so fields with an API limit use this formatter and counter.
final class Utf16LengthLimitingTextInputFormatter extends TextInputFormatter {
  const Utf16LengthLimitingTextInputFormatter(this.maxLength);

  final int maxLength;

  @override
  TextEditingValue formatEditUpdate(
    TextEditingValue oldValue,
    TextEditingValue newValue,
  ) {
    if (newValue.text.length <= maxLength) {
      return newValue;
    }
    // Already full: the edit is refused (as Flutter's own limiter does).
    if (oldValue.text.length == maxLength && oldValue.selection.isCollapsed) {
      return oldValue;
    }
    final text = truncateUtf16(newValue.text, maxLength);
    final offset = math.min(
      math.max(newValue.selection.extentOffset, 0),
      text.length,
    );
    return TextEditingValue(
      text: text,
      selection: TextSelection.collapsed(offset: offset),
    );
  }
}

/// [text] cut to at most [maxLength] UTF-16 code units at a grapheme
/// boundary, so an emoji or a combined character is never split.
String truncateUtf16(String text, int maxLength) {
  if (text.length <= maxLength) {
    return text;
  }
  final buffer = StringBuffer();
  var length = 0;
  for (final grapheme in text.characters) {
    if (length + grapheme.length > maxLength) {
      break;
    }
    buffer.write(grapheme);
    length += grapheme.length;
  }
  return buffer.toString();
}

/// [decoration] with the Material counter (`n/max`, remaining-count
/// semantics) computed in UTF-16 code units for [text].
InputDecoration withUtf16Counter(
  BuildContext context,
  InputDecoration decoration, {
  required String text,
  required int maxLength,
}) => decoration.copyWith(
  counterText: AppLocalizations.of(context)
      .textLengthCounter(text.length, maxLength),
  semanticCounterText: MaterialLocalizations.of(context)
      .remainingTextFieldCharacterCount(math.max(0, maxLength - text.length)),
);
