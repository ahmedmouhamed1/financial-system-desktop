import '../../../core/money/money.dart';

/// FR-CLI-3 tab 1.
class ClientSummary {
  const ClientSummary({
    required this.id,
    required this.name,
    required this.phone,
    required this.balance,
    required this.totalPurchases,
    required this.totalPaid,
    required this.nextDueAmount,
    required this.overdueAmount,
    this.nextDueDate,
  });

  factory ClientSummary.fromJson(Map<String, dynamic> json) => ClientSummary(
        id: json['id'] as String,
        name: json['name'] as String? ?? '',
        phone: json['phone'] as String? ?? '',
        balance: Money.parse(json['balance']?.toString() ?? '0'),
        totalPurchases: Money.parse(json['totalPurchases']?.toString() ?? '0'),
        totalPaid: Money.parse(json['totalPaid']?.toString() ?? '0'),
        nextDueAmount: Money.parse(json['nextDueAmount']?.toString() ?? '0'),
        overdueAmount: Money.parse(json['overdueAmount']?.toString() ?? '0'),
        nextDueDate: json['nextDueDate'] == null ? null : DateTime.parse(json['nextDueDate'] as String),
      );

  final String id;
  final String name;
  final String phone;
  final Money balance;
  final Money totalPurchases;
  final Money totalPaid;
  final Money nextDueAmount;
  final Money overdueAmount;
  final DateTime? nextDueDate;

  bool get hasOverdue => !overdueAmount.isZero;
  bool get isCredit => balance.isNegative;
}

/// FR-CLI-3 tab 2.
class LedgerEntry {
  const LedgerEntry({
    required this.id,
    required this.dateUtc,
    required this.type,
    required this.debit,
    required this.credit,
    required this.balanceAfter,
    required this.items,
    this.referenceNumber,
    this.description,
  });

  factory LedgerEntry.fromJson(Map<String, dynamic> json) => LedgerEntry(
        id: json['id'] as String,
        dateUtc: DateTime.tryParse(json['dateUtc'] as String? ?? '') ?? DateTime.now().toUtc(),
        type: json['type'] as String? ?? '',
        referenceNumber: json['referenceNumber'] as String?,
        description: json['description'] as String?,
        debit: Money.parse(json['debit']?.toString() ?? '0'),
        credit: Money.parse(json['credit']?.toString() ?? '0'),
        balanceAfter: Money.parse(json['balanceAfter']?.toString() ?? '0'),
        items: (json['items'] as List<dynamic>? ?? const []).map((e) => e.toString()).toList(growable: false),
      );

  final String id;
  final DateTime dateUtc;
  final String type;
  final String? referenceNumber;
  final String? description;
  final Money debit;
  final Money credit;
  final Money balanceAfter;
  final List<String> items;
}

class LedgerPage {
  const LedgerPage({required this.items, required this.page, required this.pageSize, required this.totalCount});

  factory LedgerPage.fromJson(Map<String, dynamic> json) => LedgerPage(
        items: (json['items'] as List<dynamic>)
            .map((e) => LedgerEntry.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
        page: json['page'] as int? ?? 1,
        pageSize: json['pageSize'] as int? ?? 50,
        totalCount: json['totalCount'] as int? ?? 0,
      );

  final List<LedgerEntry> items;
  final int page;
  final int pageSize;
  final int totalCount;
}

/// FR-CLI-3 tab 3.
class ClientScheduleItem {
  const ClientScheduleItem({
    required this.id,
    required this.saleDocumentId,
    required this.installmentNo,
    required this.dueDate,
    required this.amount,
    required this.paidAmount,
    required this.outstanding,
    required this.status,
  });

  factory ClientScheduleItem.fromJson(Map<String, dynamic> json) => ClientScheduleItem(
        id: json['id'] as String,
        saleDocumentId: json['saleDocumentId'] as String,
        installmentNo: json['installmentNo'] as int? ?? 1,
        dueDate: DateTime.parse(json['dueDate'] as String),
        amount: Money.parse(json['amount']?.toString() ?? '0'),
        paidAmount: Money.parse(json['paidAmount']?.toString() ?? '0'),
        outstanding: Money.parse(json['outstanding']?.toString() ?? '0'),
        status: json['status'] as String? ?? 'Upcoming',
      );

  final String id;
  final String saleDocumentId;
  final int installmentNo;
  final DateTime dueDate;
  final Money amount;
  final Money paidAmount;
  final Money outstanding;
  final String status;
}

class PaymentAllocation {
  const PaymentAllocation({required this.scheduleItemId, required this.amount});

  factory PaymentAllocation.fromJson(Map<String, dynamic> json) => PaymentAllocation(
        scheduleItemId: json['scheduleItemId'] as String,
        amount: Money.parse(json['amount']?.toString() ?? '0'),
      );

  final String scheduleItemId;
  final Money amount;
}

class ClientPayment {
  const ClientPayment({
    required this.id,
    this.number,
    required this.clientId,
    required this.dateUtc,
    required this.amount,
    required this.method,
    required this.status,
    required this.allocations,
    this.note,
  });

  factory ClientPayment.fromJson(Map<String, dynamic> json) => ClientPayment(
        id: json['id'] as String,
        number: json['number'] as String?,
        clientId: json['clientId'] as String,
        dateUtc: DateTime.tryParse(json['dateUtc'] as String? ?? '') ?? DateTime.now().toUtc(),
        amount: Money.parse(json['amount']?.toString() ?? '0'),
        method: json['method'] as String? ?? 'Cash',
        note: json['note'] as String?,
        status: json['status'] as String? ?? 'Posted',
        allocations: (json['allocations'] as List<dynamic>? ?? const [])
            .map((e) => PaymentAllocation.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
      );

  final String id;

  /// Serial number (PY-000001), used for the receipt and the saved PDF. Null for old payments.
  final String? number;
  final String clientId;
  final DateTime dateUtc;
  final Money amount;
  final String method;
  final String? note;
  final String status;
  final List<PaymentAllocation> allocations;
}
