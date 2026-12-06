import '../../../core/money/money.dart';

class SaleLine {
  const SaleLine({
    required this.id,
    required this.stockItemId,
    required this.itemCode,
    required this.itemName,
    required this.quantity,
    required this.unitPrice,
    required this.lineTotal,
  });

  factory SaleLine.fromJson(Map<String, dynamic> json) => SaleLine(
        id: json['id'] as String,
        stockItemId: json['stockItemId'] as String,
        itemCode: json['itemCode'] as String? ?? '',
        itemName: json['itemName'] as String? ?? '',
        quantity: double.tryParse(json['quantity']?.toString() ?? '0') ?? 0,
        unitPrice: Money.parse(json['unitPrice']?.toString() ?? '0'),
        lineTotal: Money.parse(json['lineTotal']?.toString() ?? '0'),
      );

  final String id;
  final String stockItemId;
  final String itemCode;
  final String itemName;
  final double quantity;
  final Money unitPrice;
  final Money lineTotal;
}

/// BR-8: the API computes the status on read.
class ScheduleItem {
  const ScheduleItem({
    required this.id,
    required this.installmentNo,
    required this.dueDate,
    required this.amount,
    required this.paidAmount,
    required this.outstanding,
    required this.status,
  });

  factory ScheduleItem.fromJson(Map<String, dynamic> json) => ScheduleItem(
        id: json['id'] as String,
        installmentNo: json['installmentNo'] as int? ?? 1,
        dueDate: DateTime.parse(json['dueDate'] as String),
        amount: Money.parse(json['amount']?.toString() ?? '0'),
        paidAmount: Money.parse(json['paidAmount']?.toString() ?? '0'),
        outstanding: Money.parse(json['outstanding']?.toString() ?? '0'),
        status: json['status'] as String? ?? 'Upcoming',
      );

  final String id;
  final int installmentNo;
  final DateTime dueDate;
  final Money amount;
  final Money paidAmount;
  final Money outstanding;
  final String status;
}

class Sale {
  const Sale({
    required this.id,
    required this.number,
    required this.dateUtc,
    required this.clientId,
    required this.subtotal,
    required this.discount,
    required this.total,
    required this.paidNow,
    required this.remaining,
    required this.paymentMethod,
    required this.status,
    required this.lines,
    required this.schedule,
    this.notes,
    this.clientName,
    this.isWalkIn = false,
    this.amountTendered,
    this.changeDue,
  });

  factory Sale.fromJson(Map<String, dynamic> json) => Sale(
        id: json['id'] as String,
        number: json['number'] as String? ?? '',
        dateUtc: DateTime.tryParse(json['dateUtc'] as String? ?? '') ?? DateTime.now().toUtc(),
        clientId: json['clientId'] as String,
        subtotal: Money.parse(json['subtotal']?.toString() ?? '0'),
        discount: Money.parse(json['discount']?.toString() ?? '0'),
        total: Money.parse(json['total']?.toString() ?? '0'),
        paidNow: Money.parse(json['paidNow']?.toString() ?? '0'),
        remaining: Money.parse(json['remaining']?.toString() ?? '0'),
        paymentMethod: json['paymentMethod'] as String? ?? 'Cash',
        status: json['status'] as String? ?? 'Posted',
        notes: json['notes'] as String?,
        clientName: json['clientName'] as String?,
        isWalkIn: json['isWalkIn'] as bool? ?? false,
        amountTendered: json['amountTendered'] == null ? null : Money.parse(json['amountTendered'].toString()),
        changeDue: json['changeDue'] == null ? null : Money.parse(json['changeDue'].toString()),
        lines: (json['lines'] as List<dynamic>? ?? const [])
            .map((e) => SaleLine.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
        schedule: (json['schedule'] as List<dynamic>? ?? const [])
            .map((e) => ScheduleItem.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
      );

  final String id;
  final String number;
  final DateTime dateUtc;
  final String clientId;
  final Money subtotal;
  final Money discount;
  final Money total;
  final Money paidNow;
  final Money remaining;
  final String paymentMethod;
  final String status;
  final String? notes;
  final List<SaleLine> lines;
  final List<ScheduleItem> schedule;

  /// Client display name, when the API included it.
  final String? clientName;

  /// True for a cashier sale to the built-in cash customer.
  final bool isWalkIn;

  /// Cash handed over by the customer and the change returned (only on the response to the POST).
  final Money? amountTendered;
  final Money? changeDue;
}

class SalePage {
  const SalePage({required this.items, required this.page, required this.pageSize, required this.totalCount});

  factory SalePage.fromJson(Map<String, dynamic> json) => SalePage(
        items: (json['items'] as List<dynamic>)
            .map((e) => Sale.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
        page: json['page'] as int? ?? 1,
        pageSize: json['pageSize'] as int? ?? 25,
        totalCount: json['totalCount'] as int? ?? 0,
      );

  final List<Sale> items;
  final int page;
  final int pageSize;
  final int totalCount;
}

/// Preview row for the plan panel; mirrors BR-6 locally so the user sees the split before saving.
class PlannedInstallment {
  const PlannedInstallment(this.number, this.dueDate, this.amount);

  final int number;
  final DateTime dueDate;
  final Money amount;

  /// Same rounding rule as the server: last instalment absorbs the difference.
  static List<PlannedInstallment> build({
    required Money remaining,
    required int count,
    required DateTime firstDue,
    required String interval,
  }) {
    if (remaining.minorUnits <= 0 || count <= 0) {
      return const [];
    }

    final each = (remaining.minorUnits / count).round();
    final result = <PlannedInstallment>[];
    for (var i = 1; i <= count; i++) {
      final amount = i == count ? remaining.minorUnits - each * (count - 1) : each;
      // Same as the server: each date is counted from the first one (Jan 31, Feb 28, Mar 31).
      result.add(PlannedInstallment(i, _advance(firstDue, interval, i - 1), Money.fromMinorUnits(amount)));
    }

    return result;
  }

  static DateTime _advance(DateTime date, String interval, int steps) {
    if (interval == 'weekly') {
      return date.add(Duration(days: 7 * steps));
    }

    final monthIndex = date.month - 1 + steps;
    final year = date.year + monthIndex ~/ 12;
    final normalizedMonth = monthIndex % 12 + 1;
    final lastDay = DateTime(year, normalizedMonth + 1, 0).day;
    return DateTime(year, normalizedMonth, date.day > lastDay ? lastDay : date.day);
  }
}
