import '../../../core/money/money.dart';

/// FR-STK-1/2. Prices are [Money] (integer minor units); quantities use decimal strings from the API and
/// are kept as double only for display and input, never for money arithmetic.
class StockItem {
  const StockItem({
    required this.id,
    required this.code,
    this.barcode,
    required this.nameEn,
    required this.nameAr,
    required this.unit,
    required this.purchasePrice,
    required this.salePrice,
    required this.quantityOnHand,
    required this.lowStockThreshold,
    required this.isArchived,
    required this.isLowStock,
    this.version = 0,
    this.category,
    this.notes,
  });

  factory StockItem.fromJson(Map<String, dynamic> json) => StockItem(
        id: json['id'] as String,
        code: json['code'] as String? ?? '',
        barcode: json['barcode'] as String?,
        nameEn: json['nameEn'] as String? ?? '',
        nameAr: json['nameAr'] as String?,
        unit: json['unit'] as String? ?? 'piece',
        purchasePrice: Money.parse(json['purchasePrice']?.toString() ?? '0'),
        salePrice: Money.parse(json['salePrice']?.toString() ?? '0'),
        quantityOnHand: double.tryParse(json['quantityOnHand']?.toString() ?? '0') ?? 0,
        lowStockThreshold: double.tryParse(json['lowStockThreshold']?.toString() ?? '0') ?? 0,
        isArchived: json['isArchived'] as bool? ?? false,
        isLowStock: json['isLowStock'] as bool? ?? false,
        version: json['version'] as int? ?? 0,
        category: json['category'] as String?,
        notes: json['notes'] as String?,
      );

  final String id;
  final String code;

  /// Scannable barcode (EAN-13, UPC, Code 128 value), or null when the item has none yet.
  final String? barcode;

  /// The value printed on labels: the barcode, or the item code (encoded as Code 128) when there is none.
  String get labelValue =>
      (barcode != null && barcode!.trim().isNotEmpty) ? barcode! : code;
  final String nameEn;
  final String? nameAr;
  final String unit;
  final Money purchasePrice;
  final Money salePrice;
  final double quantityOnHand;
  final double lowStockThreshold;
  final bool isArchived;
  final bool isLowStock;

  /// BR-10: echoed back as `expectedVersion` when saving an edit so a stale form gets a 409.
  final int version;

  final String? category;
  final String? notes;

  /// Section 9.1: display the name for the active language, falling back to the other one.
  String displayName(String languageCode) =>
      languageCode == 'ar' && (nameAr?.trim().isNotEmpty ?? false) ? nameAr! : nameEn;
}

class StockPage {
  const StockPage({required this.items, required this.page, required this.pageSize, required this.totalCount});

  factory StockPage.fromJson(Map<String, dynamic> json) => StockPage(
        items: (json['items'] as List<dynamic>)
            .map((e) => StockItem.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
        page: json['page'] as int? ?? 1,
        pageSize: json['pageSize'] as int? ?? 25,
        totalCount: json['totalCount'] as int? ?? 0,
      );

  final List<StockItem> items;
  final int page;
  final int pageSize;
  final int totalCount;
}

/// BR-2: the movement keeps its own name/code snapshots.
class StockMovement {
  const StockMovement({
    required this.id,
    required this.documentType,
    required this.itemCode,
    required this.itemName,
    required this.direction,
    required this.quantity,
    required this.unitPrice,
    required this.lineTotal,
    required this.dateUtc,
  });

  factory StockMovement.fromJson(Map<String, dynamic> json) => StockMovement(
        id: json['id'] as String,
        documentType: json['documentType'] as String? ?? '',
        itemCode: json['itemCode'] as String? ?? '',
        itemName: json['itemName'] as String? ?? '',
        direction: json['direction'] as String? ?? '',
        quantity: double.tryParse(json['quantity']?.toString() ?? '0') ?? 0,
        unitPrice: Money.parse(json['unitPrice']?.toString() ?? '0'),
        lineTotal: Money.parse(json['lineTotal']?.toString() ?? '0'),
        dateUtc: DateTime.tryParse(json['dateUtc'] as String? ?? '') ?? DateTime.now().toUtc(),
      );

  final String id;
  final String documentType;
  final String itemCode;
  final String itemName;
  final String direction;
  final double quantity;
  final Money unitPrice;
  final Money lineTotal;
  final DateTime dateUtc;

  bool get isIn => direction.toLowerCase() == 'in';
}

class PriceHistory {
  const PriceHistory({
    required this.oldPurchasePrice,
    required this.newPurchasePrice,
    required this.oldSalePrice,
    required this.newSalePrice,
    required this.changedAtUtc,
  });

  factory PriceHistory.fromJson(Map<String, dynamic> json) => PriceHistory(
        oldPurchasePrice: Money.parse(json['oldPurchasePrice']?.toString() ?? '0'),
        newPurchasePrice: Money.parse(json['newPurchasePrice']?.toString() ?? '0'),
        oldSalePrice: Money.parse(json['oldSalePrice']?.toString() ?? '0'),
        newSalePrice: Money.parse(json['newSalePrice']?.toString() ?? '0'),
        changedAtUtc: DateTime.tryParse(json['changedAtUtc'] as String? ?? '') ?? DateTime.now().toUtc(),
      );

  final Money oldPurchasePrice;
  final Money newPurchasePrice;
  final Money oldSalePrice;
  final Money newSalePrice;
  final DateTime changedAtUtc;
}

class StockItemDetail {
  const StockItemDetail({required this.item, required this.priceHistory, required this.movements});

  factory StockItemDetail.fromJson(Map<String, dynamic> json) => StockItemDetail(
        item: StockItem.fromJson(json['item'] as Map<String, dynamic>),
        priceHistory: (json['priceHistory'] as List<dynamic>? ?? const [])
            .map((e) => PriceHistory.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
        movements: (json['movements'] as List<dynamic>? ?? const [])
            .map((e) => StockMovement.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
      );

  final StockItem item;
  final List<PriceHistory> priceHistory;
  final List<StockMovement> movements;
}

class StockInLine {
  const StockInLine({
    required this.stockItemId,
    required this.itemCode,
    required this.itemName,
    required this.quantity,
    required this.unitCost,
    required this.lineTotal,
  });

  factory StockInLine.fromJson(Map<String, dynamic> json) => StockInLine(
        stockItemId: json['stockItemId'] as String,
        itemCode: json['itemCode'] as String? ?? '',
        itemName: json['itemName'] as String? ?? '',
        quantity: double.tryParse(json['quantity']?.toString() ?? '0') ?? 0,
        unitCost: Money.parse(json['unitCost']?.toString() ?? '0'),
        lineTotal: Money.parse(json['lineTotal']?.toString() ?? '0'),
      );

  final String stockItemId;
  final String itemCode;
  final String itemName;
  final double quantity;
  final Money unitCost;
  final Money lineTotal;
}

class StockInDocument {
  const StockInDocument({
    required this.id,
    required this.number,
    required this.dateUtc,
    required this.totalCost,
    required this.status,
    required this.lines,
    this.supplierName,
    this.notes,
  });

  factory StockInDocument.fromJson(Map<String, dynamic> json) => StockInDocument(
        id: json['id'] as String,
        number: json['number'] as String? ?? '',
        dateUtc: DateTime.tryParse(json['dateUtc'] as String? ?? '') ?? DateTime.now().toUtc(),
        totalCost: Money.parse(json['totalCost']?.toString() ?? '0'),
        status: json['status'] as String? ?? 'Posted',
        supplierName: json['supplierName'] as String?,
        notes: json['notes'] as String?,
        lines: (json['lines'] as List<dynamic>? ?? const [])
            .map((e) => StockInLine.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
      );

  final String id;
  final String number;
  final DateTime dateUtc;
  final Money totalCost;
  final String status;
  final String? supplierName;
  final String? notes;
  final List<StockInLine> lines;
}
