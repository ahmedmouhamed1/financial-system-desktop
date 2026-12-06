import 'package:data_table_2/data_table_2.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/providers.dart';
import '../../../app/router.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../auth/application/auth_controller.dart';
import '../../../l10n/app_localizations.dart';
import '../data/stock_api.dart';
import 'stock_item_dialog.dart';

/// S5 Stock List (FR-STK-3): search, filters, table and the add-item action.
class StockListPage extends ConsumerStatefulWidget {
  const StockListPage({super.key});

  @override
  ConsumerState<StockListPage> createState() => _StockListPageState();
}

class _StockListPageState extends ConsumerState<StockListPage> {
  final _searchController = TextEditingController();

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final filters = ref.watch(stockFiltersProvider);
    final page = ref.watch(stockListProvider);
    final locale = contextLocale(context);

    return SingleChildScrollView(
      padding: const EdgeInsets.all(AppSpacing.lg),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              Expanded(child: Text(t.stock, style: theme.textTheme.headlineMedium)),
              if (ref.watch(authControllerProvider).user?.role.canManageStock ?? false)
              PrimaryButton(
                label: t.addItem,
                icon: Icons.add,
                onPressed: () => showDialog<void>(
                  context: context,
                  builder: (_) => const StockItemDialog(),
                ),
              ),
            ],
          ),
          const SizedBox(height: AppSpacing.md),
          Row(
            children: [
              Expanded(
                child: TextField(
                  controller: _searchController,
                  decoration: InputDecoration(
                    hintText: t.search,
                    prefixIcon: const Icon(Icons.search),
                  ),
                  onSubmitted: (value) =>
                      ref.read(stockFiltersProvider.notifier).state = filters.copyWith(search: value),
                ),
              ),
              const SizedBox(width: AppSpacing.md),
              FilterChip(
                label: Text(t.lowStock),
                selected: filters.lowStock,
                onSelected: (value) =>
                    ref.read(stockFiltersProvider.notifier).state = filters.copyWith(lowStock: value),
              ),
              const SizedBox(width: AppSpacing.sm),
              FilterChip(
                label: Text(t.archived),
                selected: filters.archived,
                onSelected: (value) =>
                    ref.read(stockFiltersProvider.notifier).state = filters.copyWith(archived: value),
              ),
              const SizedBox(width: AppSpacing.md),
              DropdownButton<String>(
                value: filters.sort,
                onChanged: (value) {
                  if (value != null) {
                    ref.read(stockFiltersProvider.notifier).state = filters.copyWith(sort: value);
                  }
                },
                items: [
                  DropdownMenuItem(value: 'name', child: Text(t.itemName)),
                  DropdownMenuItem(value: 'code', child: Text(t.itemCode)),
                  DropdownMenuItem(value: 'quantity', child: Text(t.quantity)),
                ],
              ),
            ],
          ),
          const SizedBox(height: AppSpacing.lg),
          page.when(
            loading: () => const LoadingSkeleton(),
            error: (error, _) => ErrorState(
              message: error is ApiException ? error.message : error.toString(),
              onRetry: () => ref.invalidate(stockListProvider),
              retryLabel: t.retry,
            ),
            data: (data) => data.items.isEmpty
                ? EmptyState(message: t.noStockItems, icon: Icons.inventory_2_outlined)
                : Card(
                    child: SizedBox(
                      height: 52.0 * (data.items.length + 1),
                      child: DataTable2(
                        columnSpacing: AppSpacing.md,
                        horizontalMargin: AppSpacing.md,
                        minWidth: 900,
                        columns: [
                          DataColumn2(label: Text(t.itemCode), size: ColumnSize.S),
                          DataColumn2(label: Text(t.itemName), size: ColumnSize.L),
                          DataColumn2(label: Text(t.quantity), numeric: true, size: ColumnSize.S),
                          DataColumn2(label: Text(t.purchasePrice), numeric: true, size: ColumnSize.S),
                          DataColumn2(label: Text(t.salePrice), numeric: true, size: ColumnSize.S),
                          DataColumn2(label: Text(t.lowStock), size: ColumnSize.S),
                          const DataColumn2(label: Text(''), size: ColumnSize.S),
                        ],
                        rows: data.items.map((item) {
                          return DataRow2(
                            onTap: () => context.go('${AppRoutes.stock}/${item.id}'),
                            cells: [
                              DataCell(Text(item.code)),
                              DataCell(Text(item.displayName(ref.watch(activeLanguageCodeProvider)))),
                              DataCell(Text(formatQuantity(item.quantityOnHand, locale: locale))),
                              DataCell(Text(formatMoney(item.purchasePrice, locale: locale, symbol: 'EGP'))),
                              DataCell(Text(formatMoney(item.salePrice, locale: locale, symbol: 'EGP'))),
                              DataCell(
                                item.isLowStock
                                    ? StatusChip(label: t.lowStock, color: AppColors.warning)
                                    : const SizedBox.shrink(),
                              ),
                              DataCell(
                                IconButton(
                                  tooltip: t.archive,
                                  icon: const Icon(Icons.archive_outlined, size: 18),
                                  onPressed: item.isArchived
                                      ? null
                                      : () async {
                                          await ref.read(stockApiProvider).archiveItem(item.id);
                                          ref.invalidate(stockListProvider);
                                        },
                                ),
                              ),
                            ],
                          );
                        }).toList(growable: false),
                      ),
                    ),
                  ),
          ),
        ],
      ),
    );
  }
}
