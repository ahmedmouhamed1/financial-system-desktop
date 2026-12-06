import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../features/audit/presentation/audit_log_page.dart';
import '../features/audit/presentation/cashier_log_page.dart';
import '../features/cashier/presentation/cashier_page.dart';
import '../features/auth/application/auth_controller.dart';
import '../features/auth/domain/auth_models.dart';
import '../features/auth/presentation/create_workspace_page.dart';
import '../features/auth/presentation/login_page.dart';
import '../features/auth/presentation/request_access_page.dart';
import '../features/clients/presentation/client_profile_page.dart';
import '../features/clients/presentation/clients_page.dart';
import '../features/dashboard/presentation/dashboard_page.dart';
import '../features/sales/presentation/new_sale_page.dart';
import '../features/settings/presentation/printing_settings_page.dart';
import '../features/settings/presentation/settings_page.dart';
import '../features/shell/presentation/shell_page.dart';
import '../features/stock/presentation/stock_in_page.dart';
import '../features/stock/presentation/stock_item_detail_page.dart';
import '../features/stock/presentation/stock_list_page.dart';
import '../features/workspace/presentation/members_page.dart';

/// Route names stay stable so screens added in later phases only extend this file.
class AppRoutes {
  const AppRoutes._();

  static const shell = '/';
  static const login = '/login';
  static const createWorkspace = '/setup';
  static const requestAccess = '/request-access';
  static const dashboard = '/';
  static const stock = '/stock';
  static const stockIn = '/stock/in';
  static const sell = '/sell';
  static const clients = '/clients';
  static const members = '/members';
  static const auditLog = '/audit';
  static const settings = '/settings';
  static const printing = '/settings/printing';
  static const cashier = '/cashier';
  static const cashierLog = '/cashier-log';

  /// FR-AUTH-1..3: reachable without a session.
  static const publicRoutes = {login, createWorkspace, requestAccess};
}

/// The redirect implements FR-AUTH-2/3: only public screens are reachable without a session, and an
/// authenticated user never sees the login form again. Every signed-in screen renders inside the shell.
final routerProvider = Provider<GoRouter>((ref) {
  final auth = ref.watch(authControllerProvider);

  return GoRouter(
    initialLocation: auth.isAuthenticated ? AppRoutes.shell : AppRoutes.login,
    debugLogDiagnostics: false,
    redirect: (context, state) {
      if (auth.restoring) {
        return null;
      }

      final path = state.matchedLocation;
      final isPublic = AppRoutes.publicRoutes.contains(path);

      if (!auth.isAuthenticated && !isPublic) {
        return AppRoutes.login;
      }

      // A cashier only sells: the till and this PC's printer settings are the only screens.
      final isCashier = auth.user?.role == UserRole.cashier;
      if (auth.isAuthenticated && isCashier && path != AppRoutes.cashier && path != AppRoutes.printing) {
        return AppRoutes.cashier;
      }

      if (auth.isAuthenticated && path == AppRoutes.cashierLog && !(auth.user?.role.canManageUsers ?? false)) {
        return AppRoutes.shell;
      }

      if (auth.isAuthenticated && path == AppRoutes.stockIn && !(auth.user?.role.canManageStock ?? false)) {
        return AppRoutes.stock;
      }

      if (auth.isAuthenticated && isPublic) {
        return AppRoutes.shell;
      }

      return null;
    },
    routes: [
      GoRoute(path: AppRoutes.login, builder: (context, state) => const LoginPage()),
      GoRoute(path: AppRoutes.createWorkspace, builder: (context, state) => const CreateWorkspacePage()),
      GoRoute(path: AppRoutes.requestAccess, builder: (context, state) => const RequestAccessPage()),
      ShellRoute(
        builder: (context, state, child) => ShellPage(child: child),
        routes: [
          GoRoute(path: AppRoutes.dashboard, builder: (context, state) => const DashboardPage()),
          GoRoute(path: AppRoutes.stock, builder: (context, state) => const StockListPage()),
          GoRoute(path: AppRoutes.stockIn, builder: (context, state) => const StockInPage()),
          GoRoute(
            path: '${AppRoutes.stock}/:id',
            builder: (context, state) => StockItemDetailPage(itemId: state.pathParameters['id']!),
          ),
          GoRoute(path: AppRoutes.sell, builder: (context, state) => const NewSalePage()),
          GoRoute(path: AppRoutes.clients, builder: (context, state) => const ClientsPage()),
          GoRoute(
            path: '${AppRoutes.clients}/:id',
            builder: (context, state) => ClientProfilePage(clientId: state.pathParameters['id']!),
          ),
          GoRoute(path: AppRoutes.members, builder: (context, state) => const MembersPage()),
          GoRoute(path: AppRoutes.auditLog, builder: (context, state) => const AuditLogPage()),
          GoRoute(path: AppRoutes.settings, builder: (context, state) => const SettingsPage()),
          GoRoute(path: AppRoutes.printing, builder: (context, state) => const PrintingSettingsPage()),
          GoRoute(path: AppRoutes.cashier, builder: (context, state) => const CashierPage()),
          GoRoute(path: AppRoutes.cashierLog, builder: (context, state) => const CashierLogPage()),
        ],
      ),
    ],
  );
});
