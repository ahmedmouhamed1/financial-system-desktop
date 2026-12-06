import 'package:finance_workspace/core/money/money.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('Money (Section 6: never use double for money)', () {
    test('parses the API decimal string into exact minor units', () {
      expect(Money.parse('1250.50').minorUnits, 125050);
      expect(Money.parse('0.05').minorUnits, 5);
      expect(Money.parse('-12.5').minorUnits, -1250);
      expect(Money.parse('10').minorUnits, 1000);
      expect(Money.parse('').minorUnits, 0);
    });

    test('round-trips to the API string with two decimals', () {
      expect(Money.parse('1250.5').toApiString(), '1250.50');
      expect(Money.fromMinorUnits(33333).toApiString(), '333.33');
      expect(Money.fromMinorUnits(-100).toApiString(), '-1.00');
    });

    test('adds and subtracts without floating point drift', () {
      final sum = Money.parse('0.10') + Money.parse('0.20');
      expect(sum.toApiString(), '0.30');
      expect((Money.parse('1000.00') - Money.parse('666.66')).toApiString(), '333.34');
    });

    test('is negative when the client is owed money (BR-5 credit)', () {
      expect(Money.parse('-100').isNegative, isTrue);
      expect(Money.parse('-100').asDouble, -100.0);
    });
  });
}
