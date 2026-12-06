import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api_client.dart';
import '../domain/sale_models.dart';

/// HTTP access to API-20..22.
class SalesApi {
  SalesApi(this._client);

  final ApiClient _client;

  Future<Sale> create({
    /// Null sells to the walk-in cash customer (cashier mode; must be paid in full).
    required String? clientId,
    required List<({String stockItemId, String quantity, String? unitPrice})> lines,
    required String discount,
    required String paidNow,
    required String paymentMethod,
    String? notes,
    Map<String, dynamic>? plan,
    String? amountTendered,
    String? idempotencyKey,
  }) async {
    final response = await _client.post('/sales', body: {
      'clientId': clientId,
      'lines': lines
          .map((line) => {
                'stockItemId': line.stockItemId,
                'quantity': line.quantity,
                'unitPrice': line.unitPrice,
              })
          .toList(growable: false),
      'discount': discount,
      'paidNow': paidNow,
      'paymentMethod': paymentMethod,
      'notes': notes,
      'plan': plan,
      if (amountTendered != null) 'amountTendered': amountTendered,
    }, headers: idempotencyKey == null ? null : {'Idempotency-Key': idempotencyKey});
    return Sale.fromJson(response.data as Map<String, dynamic>);
  }

  Future<SalePage> list({String? clientId, int page = 1, int pageSize = 25}) async {
    final response = await _client.get('/sales', query: {
      if (clientId != null) 'clientId': clientId,
      'page': page,
      'pageSize': pageSize,
    });
    return SalePage.fromJson(response.data as Map<String, dynamic>);
  }

  Future<Sale> get(String id) async {
    final response = await _client.get('/sales/$id');
    return Sale.fromJson(response.data as Map<String, dynamic>);
  }

  Future<Sale> voidSale(String id) async {
    final response = await _client.post('/sales/$id/void', body: const {});
    return Sale.fromJson(response.data as Map<String, dynamic>);
  }
}

final salesApiProvider = Provider<SalesApi>((ref) => SalesApi(ref.watch(apiClientProvider)));

final clientSalesProvider = FutureProvider.family<SalePage, String>(
  (ref, clientId) => ref.watch(salesApiProvider).list(clientId: clientId),
);
