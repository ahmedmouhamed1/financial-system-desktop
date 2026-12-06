import '../../../core/money/money.dart';

/// FR-CLI-1/2 with the account figures shown in the list.
class Client {
  const Client({
    required this.id,
    required this.name,
    required this.phone,
    required this.balance,
    required this.totalPurchases,
    required this.overdueAmount,
    this.phone2,
    this.address,
    this.notes,
    this.nextDueDate,
    this.isArchived = false,
  });

  factory Client.fromJson(Map<String, dynamic> json) => Client(
        id: json['id'] as String,
        name: json['name'] as String? ?? '',
        phone: json['phone'] as String? ?? '',
        phone2: json['phone2'] as String?,
        address: json['address'] as String?,
        notes: json['notes'] as String?,
        isArchived: json['isArchived'] as bool? ?? false,
        balance: Money.parse(json['balance']?.toString() ?? '0'),
        totalPurchases: Money.parse(json['totalPurchases']?.toString() ?? '0'),
        overdueAmount: Money.parse(json['overdueAmount']?.toString() ?? '0'),
        nextDueDate: json['nextDueDate'] == null ? null : DateTime.parse(json['nextDueDate'] as String),
      );

  final String id;
  final String name;
  final String phone;
  final String? phone2;
  final String? address;
  final String? notes;
  final bool isArchived;

  /// BR-5: positive means the client owes money; negative is a credit.
  final Money balance;
  final Money totalPurchases;
  final Money overdueAmount;
  final DateTime? nextDueDate;

  bool get hasOverdue => !overdueAmount.isZero;
}

class ClientPage {
  const ClientPage({required this.items, required this.page, required this.pageSize, required this.totalCount});

  factory ClientPage.fromJson(Map<String, dynamic> json) => ClientPage(
        items: (json['items'] as List<dynamic>)
            .map((e) => Client.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
        page: json['page'] as int? ?? 1,
        pageSize: json['pageSize'] as int? ?? 25,
        totalCount: json['totalCount'] as int? ?? 0,
      );

  final List<Client> items;
  final int page;
  final int pageSize;
  final int totalCount;
}
