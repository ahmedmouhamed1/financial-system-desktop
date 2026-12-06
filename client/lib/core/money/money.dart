import 'package:flutter/widgets.dart';

/// A monetary value held as integer minor units so no binary float ever touches money (Section 6).
///
/// The API sends money as decimal strings ("1250.50"), which is what [Money.parse] expects.
@immutable
class Money implements Comparable<Money> {
  const Money.fromMinorUnits(this.minorUnits);

  const Money.zero() : minorUnits = 0;

  /// Parses the API representation. Accepts "1250.50", "-12.5" and "1250.5".
  factory Money.parse(String value) {
    final trimmed = value.trim();
    if (trimmed.isEmpty) {
      return const Money.zero();
    }

    final negative = trimmed.startsWith('-');
    final digits = negative ? trimmed.substring(1) : trimmed;
    final parts = digits.split('.');

    final whole = int.parse(parts[0].isEmpty ? '0' : parts[0]);
    var fraction = parts.length > 1 ? parts[1] : '';
    if (fraction.length > 2) {
      fraction = fraction.substring(0, 2);
    } else {
      fraction = fraction.padRight(2, '0');
    }

    final units = whole * 100 + (fraction.isEmpty ? 0 : int.parse(fraction));
    return Money.fromMinorUnits(negative ? -units : units);
  }

  /// Money from a whole/fraction pair of decimals, used by forms.
  factory Money.fromDecimalString(String value) => Money.parse(value);

  final int minorUnits;

  double get asDouble => minorUnits / 100;

  /// The JSON representation the API expects: always two decimals, always a string.
  String toApiString() {
    final sign = minorUnits < 0 ? '-' : '';
    final absolute = minorUnits.abs();
    final whole = absolute ~/ 100;
    final cents = (absolute % 100).toString().padLeft(2, '0');
    return '$sign$whole.$cents';
  }

  Money operator +(Money other) => Money.fromMinorUnits(minorUnits + other.minorUnits);

  Money operator -(Money other) => Money.fromMinorUnits(minorUnits - other.minorUnits);

  bool get isZero => minorUnits == 0;

  bool get isNegative => minorUnits < 0;

  @override
  int compareTo(Money other) => minorUnits.compareTo(other.minorUnits);

  @override
  bool operator ==(Object other) => other is Money && other.minorUnits == minorUnits;

  @override
  int get hashCode => minorUnits.hashCode;

  @override
  String toString() => toApiString();
}
