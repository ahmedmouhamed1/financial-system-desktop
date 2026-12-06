import '../../../core/money/money.dart';

class DuePayment {
  const DuePayment({
    required this.clientId,
    required this.clientName,
    required this.phone,
    required this.dueDate,
    required this.outstanding,
    required this.status,
  });

  factory DuePayment.fromJson(Map<String, dynamic> json) => DuePayment(
        clientId: json['clientId'] as String,
        clientName: json['clientName'] as String? ?? '',
        phone: json['phone'] as String? ?? '',
        dueDate: DateTime.parse(json['dueDate'] as String),
        outstanding: Money.parse(json['outstanding']?.toString() ?? '0'),
        status: json['status'] as String? ?? 'Upcoming',
      );

  final String clientId;
  final String clientName;
  final String phone;
  final DateTime dueDate;
  final Money outstanding;
  final String status;
}

class SalesPoint {
  const SalesPoint({required this.date, required this.total});

  factory SalesPoint.fromJson(Map<String, dynamic> json) => SalesPoint(
        date: DateTime.parse(json['date'] as String),
        total: Money.parse(json['total']?.toString() ?? '0'),
      );

  final DateTime date;
  final Money total;
}

/// FR-DASH / API-31.
class DashboardData {
  const DashboardData({
    required this.stockValueAtCost,
    required this.itemsBelowThreshold,
    required this.todaySales,
    required this.totalReceivables,
    required this.overdueReceivables,
    required this.dueInNextSevenDays,
    required this.salesLast30Days,
  });

  factory DashboardData.fromJson(Map<String, dynamic> json) => DashboardData(
        stockValueAtCost: Money.parse(json['stockValueAtCost']?.toString() ?? '0'),
        itemsBelowThreshold: json['itemsBelowThreshold'] as int? ?? 0,
        todaySales: Money.parse(json['todaySales']?.toString() ?? '0'),
        totalReceivables: Money.parse(json['totalReceivables']?.toString() ?? '0'),
        overdueReceivables: Money.parse(json['overdueReceivables']?.toString() ?? '0'),
        dueInNextSevenDays: (json['dueInNextSevenDays'] as List<dynamic>? ?? const [])
            .map((e) => DuePayment.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
        salesLast30Days: (json['salesLast30Days'] as List<dynamic>? ?? const [])
            .map((e) => SalesPoint.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
      );

  final Money stockValueAtCost;
  final int itemsBelowThreshold;
  final Money todaySales;
  final Money totalReceivables;
  final Money overdueReceivables;
  final List<DuePayment> dueInNextSevenDays;
  final List<SalesPoint> salesLast30Days;
}

/// FR-SET / API-32.
class WorkspaceSettings {
  const WorkspaceSettings({
    required this.language,
    required this.theme,
    required this.currencyCode,
    required this.currencySymbol,
    required this.dateFormat,
    required this.defaultLowStockThreshold,
    required this.allowStaffPriceOverride,
    required this.useArabicIndicDigits,
  });

  factory WorkspaceSettings.fromJson(Map<String, dynamic> json) => WorkspaceSettings(
        language: json['language'] as String? ?? 'en',
        theme: json['theme'] as String? ?? 'light',
        currencyCode: json['currencyCode'] as String? ?? 'EGP',
        currencySymbol: json['currencySymbol'] as String? ?? 'ج.م',
        dateFormat: json['dateFormat'] as String? ?? 'dd/MM/yyyy',
        defaultLowStockThreshold: double.tryParse(json['defaultLowStockThreshold']?.toString() ?? '5') ?? 5,
        allowStaffPriceOverride: json['allowStaffPriceOverride'] as bool? ?? false,
        useArabicIndicDigits: json['useArabicIndicDigits'] as bool? ?? false,
      );

  final String language;
  final String theme;
  final String currencyCode;
  final String currencySymbol;
  final String dateFormat;
  final double defaultLowStockThreshold;
  final bool allowStaffPriceOverride;
  final bool useArabicIndicDigits;
}

/// FR-AUD / API-33.
class AuditLogEntry {
  const AuditLogEntry({
    required this.id,
    required this.createdAtUtc,
    required this.action,
    required this.entityType,
    this.userId,
    this.userName,
    this.entityId,
    this.detailsJson,
  });

  factory AuditLogEntry.fromJson(Map<String, dynamic> json) => AuditLogEntry(
        id: json['id'] as String,
        createdAtUtc: DateTime.tryParse(json['createdAtUtc'] as String? ?? '') ?? DateTime.now().toUtc(),
        userId: json['userId'] as String?,
        userName: json['userName'] as String?,
        action: json['action'] as String? ?? '',
        entityType: json['entityType'] as String? ?? '',
        entityId: json['entityId'] as String?,
        detailsJson: json['detailsJson'] as String?,
      );

  final String id;
  final DateTime createdAtUtc;
  final String? userId;
  final String? userName;
  final String action;
  final String entityType;
  final String? entityId;
  final String? detailsJson;
}

class AuditLogPageData {
  const AuditLogPageData({required this.items, required this.totalCount, required this.page, required this.pageSize});

  factory AuditLogPageData.fromJson(Map<String, dynamic> json) => AuditLogPageData(
        items: (json['items'] as List<dynamic>)
            .map((e) => AuditLogEntry.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
        totalCount: json['totalCount'] as int? ?? 0,
        page: json['page'] as int? ?? 1,
        pageSize: json['pageSize'] as int? ?? 50,
      );

  final List<AuditLogEntry> items;
  final int totalCount;
  final int page;
  final int pageSize;
}

/// The audit actions the filter offers (FR-AUD).
const List<String> auditActions = [
  'Login',
  'LoginFailed',
  'Logout',
  'UserApproved',
  'UserRejected',
  'UserCreated',
  'UserUpdated',
  'PasswordReset',
  'PriceChange',
  'StockIn',
  'Sale',
  'Payment',
  'Void',
  'Adjustment',
  'SettingsChange',
];
