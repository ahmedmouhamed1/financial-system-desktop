import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api_client.dart';
import '../../../core/errors/api_exception.dart';
import '../domain/stock_models.dart';

/// HTTP access to API-12..19.
class StockApi {
  StockApi(this._client);

  final ApiClient _client;

  Future<StockPage> listItems({
    String? search,
    bool lowStock = false,
    bool archived = false,
    String? sort,
    int page = 1,
    int pageSize = 25,
  }) async {
    final response = await _client.get('/stock-items', query: {
      if (search != null && search.trim().isNotEmpty) 'search': search.trim(),
      if (lowStock) 'lowStock': true,
      if (archived) 'archived': true,
      if (sort != null) 'sort': sort,
      'page': page,
      'pageSize': pageSize,
    });
    return StockPage.fromJson(response.data as Map<String, dynamic>);
  }

  Future<StockItemDetail> getItem(String id) async {
    final response = await _client.get('/stock-items/$id');
    return StockItemDetail.fromJson(response.data as Map<String, dynamic>);
  }

  Future<StockItem> createItem({
    required String code,
    required String nameEn,
    String? nameAr,
    required String unit,
    required String purchasePrice,
    required String salePrice,
    required String lowStockThreshold,
    String? category,
    String? notes,
    String? barcode,
  }) async {
    final response = await _client.post('/stock-items', body: {
      'barcode': barcode,
      'code': code,
      'nameEn': nameEn,
      'nameAr': nameAr,
      'unit': unit,
      'purchasePrice': purchasePrice,
      'salePrice': salePrice,
      'lowStockThreshold': lowStockThreshold,
      'category': category,
      'notes': notes,
    });
    return StockItem.fromJson(response.data as Map<String, dynamic>);
  }

  Future<StockItem> updateItem(String id, Map<String, dynamic> changes) async {
    final response = await _client.put('/stock-items/$id', body: changes);
    return StockItem.fromJson(response.data as Map<String, dynamic>);
  }

  /// Scanner lookup. Returns null when no active item has this barcode (or code).
  Future<StockItem?> findByBarcode(String barcode) async {
    try {
      final response = await _client.get('/stock-items/by-barcode/${Uri.encodeComponent(barcode.trim())}');
      return StockItem.fromJson(response.data as Map<String, dynamic>);
    } on ApiException catch (error) {
      if (error.statusCode == 404) return null;
      rethrow;
    }
  }

  /// The next free in-store EAN-13 (prefix 20) for a new item form.
  Future<String> nextBarcode() async {
    final response = await _client.get('/stock-items/next-barcode');
    return (response.data as Map<String, dynamic>)['barcode'] as String;
  }

  /// Assigns an in-store EAN-13 to an existing item without one.
  Future<StockItem> generateBarcode(String id) async {
    final response = await _client.post('/stock-items/$id/generate-barcode', body: const {});
    return StockItem.fromJson(response.data as Map<String, dynamic>);
  }

  Future<StockItem> archiveItem(String id) async {
    final response = await _client.post('/stock-items/$id/archive', body: const {});
    return StockItem.fromJson(response.data as Map<String, dynamic>);
  }

  Future<List<StockMovement>> movements(String id) async {
    final response = await _client.get('/stock-items/$id/movements');
    return (response.data as List<dynamic>)
        .map((e) => StockMovement.fromJson(e as Map<String, dynamic>))
        .toList(growable: false);
  }

  /// API-17: header fields plus lines; the server defaults unitCost to the purchase price when null.
  Future<StockInDocument> createStockIn({
    required List<({String stockItemId, String quantity, String? unitCost})> lines,
    bool updatePurchasePrice = false,
    String? supplierName,
    String? notes,
    DateTime? dateUtc,
  }) async {
    final response = await _client.post('/stock-in', body: {
      'dateUtc': dateUtc?.toUtc().toIso8601String(),
      'supplierName': supplierName,
      'notes': notes,
      'updatePurchasePrice': updatePurchasePrice,
      'lines': lines
          .map((line) => {
                'stockItemId': line.stockItemId,
                'quantity': line.quantity,
                'unitCost': line.unitCost,
              })
          .toList(growable: false),
    });
    return StockInDocument.fromJson(response.data as Map<String, dynamic>);
  }

  Future<StockInDocument> voidStockIn(String id) async {
    final response = await _client.post('/stock-in/$id/void', body: const {});
    return StockInDocument.fromJson(response.data as Map<String, dynamic>);
  }
}

final stockApiProvider = Provider<StockApi>((ref) => StockApi(ref.watch(apiClientProvider)));

/// Filter state for screen S5.
class StockFilters {
  const StockFilters({this.search = '', this.lowStock = false, this.archived = false, this.sort = 'name'});

  final String search;
  final bool lowStock;
  final bool archived;
  final String sort;

  StockFilters copyWith({String? search, bool? lowStock, bool? archived, String? sort}) => StockFilters(
        search: search ?? this.search,
        lowStock: lowStock ?? this.lowStock,
        archived: archived ?? this.archived,
        sort: sort ?? this.sort,
      );
}

final stockFiltersProvider = StateProvider<StockFilters>((ref) => const StockFilters());

final stockListProvider = FutureProvider<StockPage>((ref) async {
  final filters = ref.watch(stockFiltersProvider);
  return ref.watch(stockApiProvider).listItems(
        search: filters.search,
        lowStock: filters.lowStock,
        archived: filters.archived,
        sort: filters.sort,
      );
});

final stockItemDetailProvider = FutureProvider.family<StockItemDetail, String>(
  (ref, id) => ref.watch(stockApiProvider).getItem(id),
);
