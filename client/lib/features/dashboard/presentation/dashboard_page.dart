import 'package:fl_chart/fl_chart.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/router.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../data/reports_api.dart';

/// S4 Dashboard (FR-DASH): five KPI cards, the payments due in the next 7 days and a 30-day sales chart.
class DashboardPage extends ConsumerWidget {
  const DashboardPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final locale = contextLocale(context);
    final dashboard = ref.watch(dashboardProvider);

    return dashboard.when(
      loading: () => const Padding(padding: EdgeInsets.all(AppSpacing.lg), child: LoadingSkeleton()),
      error: (error, _) => ErrorState(
        message: error is ApiException ? error.message : error.toString(),
        onRetry: () => ref.invalidate(dashboardProvider),
        retryLabel: t.retry,
      ),
      data: (data) => SingleChildScrollView(
        padding: const EdgeInsets.all(AppSpacing.lg),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                Expanded(child: Text(t.dashboard, style: theme.textTheme.headlineMedium)),
                IconButton(
                  tooltip: t.retry,
                  icon: const Icon(Icons.refresh),
                  onPressed: () => ref.invalidate(dashboardProvider),
                ),
              ],
            ),
            const SizedBox(height: AppSpacing.lg),
            Row(
              children: [
                _KpiCard(
                  label: t.stockValue,
                  value: formatMoney(data.stockValueAtCost, locale: locale, symbol: 'EGP'),
                  icon: Icons.inventory_2_outlined,
                ),
                _KpiCard(
                  label: t.lowStockItems,
                  value: data.itemsBelowThreshold.toString(),
                  icon: Icons.warning_amber_outlined,
                  accent: data.itemsBelowThreshold > 0 ? AppColors.warning : null,
                ),
                _KpiCard(
                  label: t.todaySales,
                  value: formatMoney(data.todaySales, locale: locale, symbol: 'EGP'),
                  icon: Icons.today_outlined,
                ),
                _KpiCard(
                  label: t.receivables,
                  value: formatMoney(data.totalReceivables, locale: locale, symbol: 'EGP'),
                  icon: Icons.account_balance_wallet_outlined,
                ),
                _KpiCard(
                  label: t.overdueReceivables,
                  value: formatMoney(data.overdueReceivables, locale: locale, symbol: 'EGP'),
                  icon: Icons.error_outline,
                  accent: data.overdueReceivables.asDouble > 0 ? AppColors.danger : null,
                ),
              ],
            ),
            const SizedBox(height: AppSpacing.lg),
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  flex: 3,
                  child: Card(
                    child: Padding(
                      padding: const EdgeInsets.all(AppSpacing.md),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(t.salesLast30Days, style: theme.textTheme.titleLarge),
                          const SizedBox(height: AppSpacing.md),
                          SizedBox(
                            height: 260,
                            child: LineChart(
                              LineChartData(
                                gridData: const FlGridData(show: true, drawVerticalLine: false),
                                borderData: FlBorderData(show: false),
                                titlesData: const FlTitlesData(show: false),
                                lineBarsData: [
                                  LineChartBarData(
                                    isCurved: true,
                                    barWidth: 2,
                                    dotData: const FlDotData(show: false),
                                    color: AppColors.primary,
                                    belowBarData: BarAreaData(
                                      show: true,
                                      color: AppColors.primary.withValues(alpha: 0.10),
                                    ),
                                    spots: [
                                      for (var i = 0; i < data.salesLast30Days.length; i++)
                                        FlSpot(i.toDouble(), data.salesLast30Days[i].total.asDouble),
                                    ],
                                  ),
                                ],
                              ),
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
                const SizedBox(width: AppSpacing.lg),
                Expanded(
                  flex: 2,
                  child: Card(
                    child: Padding(
                      padding: const EdgeInsets.all(AppSpacing.md),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(t.paymentsDueIn7Days, style: theme.textTheme.titleLarge),
                          const SizedBox(height: AppSpacing.md),
                          if (data.dueInNextSevenDays.isEmpty)
                            EmptyState(message: t.emptyState, icon: Icons.event_available_outlined)
                          else
                            ...data.dueInNextSevenDays.map((due) => InkWell(
                                  onTap: () => context.go('${AppRoutes.clients}/${due.clientId}'),
                                  child: Padding(
                                    padding: const EdgeInsets.symmetric(vertical: AppSpacing.sm),
                                    child: Row(
                                      children: [
                                        Expanded(
                                          child: Column(
                                            crossAxisAlignment: CrossAxisAlignment.start,
                                            children: [
                                              Text(due.clientName, style: theme.textTheme.bodyLarge),
                                              Text(due.phone, style: theme.textTheme.labelSmall),
                                            ],
                                          ),
                                        ),
                                        Text(formatDate(due.dueDate.toUtc(), locale: locale)),
                                        const SizedBox(width: AppSpacing.md),
                                        Text(formatMoney(due.outstanding, locale: locale, symbol: 'EGP')),
                                      ],
                                    ),
                                  ),
                                )),
                        ],
                      ),
                    ),
                  ),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class _KpiCard extends StatelessWidget {
  const _KpiCard({required this.label, required this.value, required this.icon, this.accent});

  final String label;
  final String value;
  final IconData icon;
  final Color? accent;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Expanded(
      child: Card(
        margin: const EdgeInsets.only(right: AppSpacing.md),
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.md),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Icon(icon, size: 18, color: accent ?? theme.colorScheme.primary),
                  const SizedBox(width: AppSpacing.sm),
                  Expanded(child: Text(label, style: theme.textTheme.labelSmall)),
                ],
              ),
              const SizedBox(height: AppSpacing.md),
              Text(
                value,
                style: theme.textTheme.headlineMedium?.copyWith(color: accent, fontWeight: FontWeight.w700),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
