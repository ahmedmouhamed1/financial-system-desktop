import 'package:data_table_2/data_table_2.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/providers.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/format/formatters.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../auth/application/auth_controller.dart';
import '../../../l10n/app_localizations.dart';
import '../data/stock_api.dart';
import 'stock_item_dialog.dart';
import 'barcode_card.dart';

/// S7 Stock Item Detail (FR-STK-4): header, price history and movement history.
class StockItemDetailPage extends ConsumerWidget {
  const StockItemDetailPage({super.key, required this.itemId});

  final String itemId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final locale = contextLocale(context);
    final language = ref.watch(activeLanguageCodeProvider);
    final detail = ref.watch(stockItemDetailProvider(itemId));

    return detail.when(
      loading: () => const Padding(padding: EdgeInsets.all(AppSpacing.lg), child: LoadingSkeleton()),
      error: (error, _) => ErrorState(
        message: error.toString(),
        onRetry: () => ref.invalidate(stockItemDetailProvider(itemId)),
        retryLabel: t.retry,
      ),
      data: (data) {
        final item = data.item;
        return SingleChildScrollView(
          padding: const EdgeInsets.all(AppSpacing.lg),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(item.displayName(language), style: theme.textTheme.headlineMedium),
                        const SizedBox(height: AppSpacing.xs),
                        Text('${t.itemCode}: ${item.code}', style: theme.textTheme.bodyMedium),
                      ],
                    ),
                  ),
                  if (item.isLowStock) StatusChip(label: t.lowStock, color: AppColors.warning),
                  const SizedBox(width: AppSpacing.md),
                  if (ref.watch(authControllerProvider).user?.role.canManageStock ?? false)
                  IconButton(
                    tooltip: t.editItem,
                    icon: const Icon(Icons.edit_outlined),
                    onPressed: () async {
                      await showDialog<void>(
                        context: context,
                        builder: (_) => StockItemDialog(existing: {
                          'id': item.id,
                          'version': item.version,
                          'code': item.code,
                          'barcode': item.barcode,
                          'nameEn': item.nameEn,
                          'nameAr': item.nameAr,
                          'unit': item.unit,
                          'purchasePrice': item.purchasePrice.toApiString(),
                          'salePrice': item.salePrice.toApiString(),
                          'lowStockThreshold': item.lowStockThreshold.toString(),
                          'category': item.category,
                          'notes': item.notes,
                        }),
                      );
                      ref.invalidate(stockItemDetailProvider(itemId));
                    },
                  ),
                  const SizedBox(width: AppSpacing.md),
                  StatusChip(
                    label: '${t.quantity}: ${formatQuantity(item.quantityOnHand, locale: locale)}',
                    color: AppColors.primary,
                  ),
                ],
              ),
              const SizedBox(height: AppSpacing.lg),
              BarcodeCard(item: item, onChanged: () => ref.invalidate(stockItemDetailProvider(itemId))),
              const SizedBox(height: AppSpacing.lg),
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(AppSpacing.md),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(t.priceHistory, style: theme.textTheme.titleLarge),
                      const SizedBox(height: AppSpacing.md),
                      if (data.priceHistory.isEmpty)
                        EmptyState(message: t.emptyState, icon: Icons.trending_up_outlined)
                      else
                        SizedBox(
                          height: 48.0 * (data.priceHistory.length + 1),
                          child: DataTable2(
                            columns: [
                              DataColumn2(label: Text(t.date)),
                              DataColumn2(label: Text(t.purchasePrice), numeric: true),
                              DataColumn2(label: Text(t.salePrice), numeric: true),
                            ],
                            rows: data.priceHistory
                                .map((history) => DataRow2(cells: [
                                      DataCell(Text(formatDate(history.changedAtUtc, locale: locale))),
                                      DataCell(Text(
                                          '${formatMoney(history.oldPurchasePrice, locale: locale, symbol: 'EGP')} → '
                                          '${formatMoney(history.newPurchasePrice, locale: locale, symbol: 'EGP')}')),
                                      DataCell(Text(
                                          '${formatMoney(history.oldSalePrice, locale: locale, symbol: 'EGP')} → '
                                          '${formatMoney(history.newSalePrice, locale: locale, symbol: 'EGP')}')),
                                    ]))
                                .toList(growable: false),
                          ),
                        ),
                    ],
                  ),
                ),
              ),
              const SizedBox(height: AppSpacing.lg),
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(AppSpacing.md),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(t.movements, style: theme.textTheme.titleLarge),
                      const SizedBox(height: AppSpacing.md),
                      if (data.movements.isEmpty)
                        EmptyState(message: t.emptyState, icon: Icons.swap_vert)
                      else
                        SizedBox(
                          height: 48.0 * (data.movements.length + 1),
                          child: DataTable2(
                            columns: [
                              DataColumn2(label: Text(t.date)),
                              DataColumn2(label: Text(t.quantity), numeric: true),
                              DataColumn2(label: Text(t.purchasePrice), numeric: true),
                              DataColumn2(label: Text(t.status)),
                            ],
                            rows: data.movements
                                .map((movement) => DataRow2(cells: [
                                      DataCell(Text(formatDate(movement.dateUtc, locale: locale))),
                                      DataCell(Text(
                                          '${movement.isIn ? '+' : '−'}${formatQuantity(movement.quantity, locale: locale)}')),
                                      DataCell(Text(formatMoney(movement.unitPrice, locale: locale, symbol: 'EGP'))),
                                      DataCell(StatusChip(
                                        label: movement.documentType,
                                        color: movement.isIn ? AppColors.success : AppColors.danger,
                                      )),
                                    ]))
                                .toList(growable: false),
                          ),
                        ),
                    ],
                  ),
                ),
              ),
            ],
          ),
        );
      },
    );
  }
}
