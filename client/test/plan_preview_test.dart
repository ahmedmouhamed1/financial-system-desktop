import 'package:finance_workspace/core/money/money.dart';
import 'package:finance_workspace/features/sales/domain/sale_models.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('Payment plan preview (BR-6)', () {
    test('1000 in 3 installments gives 333.33, 333.33, 333.34', () {
      final plan = PlannedInstallment.build(
        remaining: Money.parse('1000.00'),
        count: 3,
        firstDue: DateTime(2026, 1, 15),
        interval: 'monthly',
      );

      expect(plan.map((i) => i.amount.toApiString()).toList(), ['333.33', '333.33', '333.34']);
      expect(plan.fold<int>(0, (sum, i) => sum + i.amount.minorUnits), 100000);
    });

    test('dates advance monthly and clamp to short months', () {
      final plan = PlannedInstallment.build(
        remaining: Money.parse('300.00'),
        count: 3,
        firstDue: DateTime(2026, 1, 31),
        interval: 'monthly',
      );

      expect(plan[0].dueDate, DateTime(2026, 1, 31));
      expect(plan[1].dueDate, DateTime(2026, 2, 28));
      expect(plan[2].dueDate, DateTime(2026, 3, 31));
    });

    test('weekly plans advance seven days', () {
      final plan = PlannedInstallment.build(
        remaining: Money.parse('200.00'),
        count: 2,
        firstDue: DateTime(2026, 5, 1),
        interval: 'weekly',
      );

      expect(plan[1].dueDate, DateTime(2026, 5, 8));
    });

    test('a zero remaining amount produces no installments', () {
      final plan = PlannedInstallment.build(
        remaining: Money.zero(),
        count: 3,
        firstDue: DateTime(2026, 1, 1),
        interval: 'monthly',
      );

      expect(plan, isEmpty);
    });
  });
}
