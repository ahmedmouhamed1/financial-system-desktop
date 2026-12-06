import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/providers.dart';
import '../../../app/router.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/widgets/language_switcher.dart';
import '../../../l10n/app_localizations.dart';
import '../../auth/application/auth_controller.dart';

/// Sidebar shell (Section 10): 260 px navigation rail, top bar and the routed content area.
/// In Arabic the rail moves to the right automatically because the row follows the text direction.
class ShellPage extends ConsumerWidget {
  const ShellPage({super.key, required this.child});

  final Widget child;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final auth = ref.watch(authControllerProvider);
    final user = auth.user;
    final location = GoRouterState.of(context).uri.path;

    return Scaffold(
      body: Row(
        children: [
          SizedBox(
            width: AppSpacing.sidebarWidth,
            child: ColoredBox(
              color: theme.colorScheme.surface,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Padding(
                    padding: const EdgeInsets.all(AppSpacing.lg),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(t.appTitle, style: theme.textTheme.titleLarge),
                        if (auth.session != null)
                          Padding(
                            padding: const EdgeInsets.only(top: AppSpacing.xs),
                            child: Text(auth.session!.workspaceCode, style: theme.textTheme.labelSmall),
                          ),
                      ],
                    ),
                  ),
                  const Divider(),
                  _NavItem(icon: Icons.qr_code_scanner, label: t.cashier, path: AppRoutes.cashier, current: location),
                if (!(user?.role.isCashier ?? false)) ...[
                  _NavItem(icon: Icons.dashboard_outlined, label: t.dashboard, path: AppRoutes.shell, current: location),
                  _NavItem(icon: Icons.inventory_2_outlined, label: t.stock, path: AppRoutes.stock, current: location),
                  if (user?.role.canManageStock ?? false)
                    _NavItem(icon: Icons.move_to_inbox_outlined, label: t.stockIn, path: AppRoutes.stockIn, current: location),
                  _NavItem(icon: Icons.point_of_sale_outlined, label: t.sellStock, path: AppRoutes.sell, current: location),
                  _NavItem(icon: Icons.people_outline, label: t.clients, path: AppRoutes.clients, current: location),
                  if (user?.role.canManageUsers ?? false)
                    _NavItem(icon: Icons.verified_user_outlined, label: t.members, path: AppRoutes.members, current: location),
                  if (user?.role.canManageUsers ?? false)
                    _NavItem(icon: Icons.manage_history_outlined, label: t.cashierLog, path: AppRoutes.cashierLog, current: location),
                  if (user?.role.canManageUsers ?? false)
                    _NavItem(icon: Icons.receipt_long_outlined, label: t.auditLog, path: AppRoutes.auditLog, current: location),
                  _NavItem(icon: Icons.settings_outlined, label: t.settings, path: AppRoutes.settings, current: location),
                ],
                  _NavItem(icon: Icons.print_outlined, label: t.printing, path: AppRoutes.printing, current: location),
                  const Spacer(),
                  Padding(
                    padding: const EdgeInsets.all(AppSpacing.md),
                    child: Text('v1.5.0', style: theme.textTheme.labelSmall, textAlign: TextAlign.center),
                  ),
                ],
              ),
            ),
          ),
          const VerticalDivider(width: 1),
          Expanded(
            child: Column(
              children: [
                Container(
                  height: 64,
                  padding: const EdgeInsets.symmetric(horizontal: AppSpacing.lg),
                  decoration: BoxDecoration(
                    color: theme.colorScheme.surface,
                    border: Border(bottom: BorderSide(color: theme.dividerColor)),
                  ),
                  child: Row(
                    children: [
                      Expanded(
                        child: Text(_titleFor(t, location), style: theme.textTheme.titleLarge),
                      ),
                      if (user != null) ...[
                        Text(user.fullName, style: theme.textTheme.bodyMedium),
                        const SizedBox(width: AppSpacing.md),
                      ],
                      const LanguageSwitcher(),
                      const SizedBox(width: AppSpacing.sm),
                      IconButton(
                        tooltip: t.theme,
                        icon: Icon(
                          theme.brightness == Brightness.dark
                              ? Icons.light_mode_outlined
                              : Icons.dark_mode_outlined,
                        ),
                        onPressed: () {
                          final notifier = ref.read(themeModeProvider.notifier);
                          notifier.state = notifier.state == ThemeMode.dark ? ThemeMode.light : ThemeMode.dark;
                        },
                      ),
                      IconButton(
                        tooltip: t.logout,
                        icon: const Icon(Icons.logout_outlined),
                        onPressed: () async {
                          await ref.read(authControllerProvider.notifier).logout();
                          if (context.mounted) {
                            context.go(AppRoutes.login);
                          }
                        },
                      ),
                    ],
                  ),
                ),
                Expanded(child: child),
              ],
            ),
          ),
        ],
      ),
    );
  }

  static String _titleFor(AppLocalizations t, String path) {
    if (path.startsWith('${AppRoutes.clients}/')) return t.clientProfile;
    return switch (path) {
      AppRoutes.stock => t.stock,
      AppRoutes.stockIn => t.stockIn,
      AppRoutes.sell => t.newSale,
      AppRoutes.clients => t.clients,
      AppRoutes.members => t.members,
      AppRoutes.auditLog => t.auditLog,
      AppRoutes.settings => t.settings,
      _ => t.dashboard,
    };
  }
}

class _NavItem extends StatelessWidget {
  const _NavItem({
    required this.icon,
    required this.label,
    required this.path,
    required this.current,
  });

  final IconData icon;
  final String label;
  final String path;
  final String current;

  bool get _selected =>
      current == path || (path != AppRoutes.shell && current.startsWith('$path/'));

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Container(
      margin: const EdgeInsets.symmetric(horizontal: AppSpacing.sm, vertical: 2),
      decoration: BoxDecoration(
        color: _selected ? theme.colorScheme.primary.withValues(alpha: 0.10) : null,
        borderRadius: BorderRadius.circular(AppSpacing.radiusInput),
      ),
      child: ListTile(
        dense: true,
        leading: Icon(icon, color: _selected ? theme.colorScheme.primary : null),
        title: Text(
          label,
          style: theme.textTheme.bodyLarge?.copyWith(
            color: _selected ? theme.colorScheme.primary : null,
            fontWeight: _selected ? FontWeight.w600 : FontWeight.w400,
          ),
        ),
        onTap: () => context.go(path),
      ),
    );
  }
}
