import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api_client.dart';
import '../../../core/errors/api_exception.dart';
import '../domain/client_models.dart';

/// HTTP access to API-23..30.
class ClientsApi {
  ClientsApi(this._client);

  final ApiClient _client;

  Future<ClientPage> list({
    String? search,
    bool hasBalance = false,
    bool overdue = false,
    int page = 1,
    int pageSize = 25,
  }) async {
    final response = await _client.get('/clients', query: {
      if (search != null && search.trim().isNotEmpty) 'search': search.trim(),
      if (hasBalance) 'hasBalance': true,
      if (overdue) 'overdue': true,
      'page': page,
      'pageSize': pageSize,
    });
    return ClientPage.fromJson(response.data as Map<String, dynamic>);
  }

  /// Cashier lookup by mobile number. Null when no customer has it.
  Future<Client?> findByPhone(String phone) async {
    try {
      final response = await _client.get('/clients/by-phone/${Uri.encodeComponent(phone)}');
      return Client.fromJson(response.data as Map<String, dynamic>);
    } on ApiException catch (error) {
      if (error.statusCode == 404) return null;
      rethrow;
    }
  }

  Future<Client> get(String id) async {
    final response = await _client.get('/clients/$id');
    return Client.fromJson(response.data as Map<String, dynamic>);
  }

  Future<Client> create({
    required String name,
    required String phone,
    String? phone2,
    String? address,
    String? notes,
  }) async {
    final response = await _client.post('/clients', body: {
      'name': name,
      'phone': phone,
      'phone2': phone2,
      'address': address,
      'notes': notes,
    });
    return Client.fromJson(response.data as Map<String, dynamic>);
  }

  Future<Client> update(
    String id, {
    String? name,
    String? phone,
    String? phone2,
    String? address,
    String? notes,
  }) async {
    final response = await _client.put('/clients/$id', body: {
      if (name != null) 'name': name,
      if (phone != null) 'phone': phone,
      if (phone2 != null) 'phone2': phone2,
      if (address != null) 'address': address,
      if (notes != null) 'notes': notes,
    });
    return Client.fromJson(response.data as Map<String, dynamic>);
  }
}

final clientsApiProvider = Provider<ClientsApi>((ref) => ClientsApi(ref.watch(apiClientProvider)));

class ClientFilters {
  const ClientFilters({this.search = '', this.hasBalance = false, this.overdue = false});

  final String search;
  final bool hasBalance;
  final bool overdue;

  ClientFilters copyWith({String? search, bool? hasBalance, bool? overdue}) => ClientFilters(
        search: search ?? this.search,
        hasBalance: hasBalance ?? this.hasBalance,
        overdue: overdue ?? this.overdue,
      );
}

final clientFiltersProvider = StateProvider<ClientFilters>((ref) => const ClientFilters());

final clientListProvider = FutureProvider<ClientPage>((ref) async {
  final filters = ref.watch(clientFiltersProvider);
  return ref.watch(clientsApiProvider).list(
        search: filters.search,
        hasBalance: filters.hasBalance,
        overdue: filters.overdue,
      );
});
