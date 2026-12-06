import 'package:flutter/widgets.dart';
import 'package:intl/intl.dart';

import '../money/money.dart';

/// FR-SET: the workspace chooses Western digits (0-9) or Arabic-Indic digits. The settings screen updates
/// this flag so every formatter picks it up without threading the setting through every widget.
class NumberFormatPrefs {
  const NumberFormatPrefs._();

  static bool arabicIndicDigits = false;
}

/// Section 9.1: numbers and dates always come from `intl` with the active locale, and the workspace's
/// digit style setting decides whether Arabic-Indic digits are used.
String formatMoney(
  Money money, {
  required String locale,
  required String symbol,
  bool? arabicIndicDigits,
}) {
  final useArabic = arabicIndicDigits ?? NumberFormatPrefs.arabicIndicDigits;
  final format = NumberFormat.currency(
    locale: useArabic ? locale : 'en',
    symbol: symbol,
    decimalDigits: 2,
  );
  return format.format(money.asDouble);
}

String formatQuantity(double value, {required String locale, bool? arabicIndicDigits}) {
  final useArabic = arabicIndicDigits ?? NumberFormatPrefs.arabicIndicDigits;
  final format = NumberFormat.decimalPatternDigits(
    locale: useArabic ? locale : 'en',
    decimalDigits: 3,
  );
  return format.format(value).replaceAll(RegExp(r'\.?0+$'), '');
}

String formatDate(DateTime utc, {required String locale}) {
  final local = utc.toLocal();
  return DateFormat.yMd(locale).format(local);
}

String formatDateTime(DateTime utc, {required String locale}) {
  final local = utc.toLocal();
  return DateFormat.yMd(locale).add_Hm().format(local);
}

/// Convenience for widgets that already have a [BuildContext].
String contextLocale(BuildContext context) => Localizations.localeOf(context).toLanguageTag();
