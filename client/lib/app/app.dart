import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../features/auth/application/auth_controller.dart';
import '../features/clients/data/clients_api.dart';
import '../features/dashboard/data/reports_api.dart';
import '../features/stock/data/stock_api.dart';
import '../l10n/app_localizations.dart';
import 'providers.dart';
import 'router.dart';
import 'theme/app_theme.dart';

/// Root widget (Section 14.3): locale and theme are Riverpod state, so switching either is instant.
///
/// Section 17 keyboard shortcuts live here so they work on every screen:
/// Ctrl+N new sale, Ctrl+F search (stock list), F5 refresh the visible data, Ctrl+L sign out.
class FinanceApp extends ConsumerWidget {
  const FinanceApp({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final locale = ref.watch(localeProvider);
    final themeMode = ref.watch(themeModeProvider);

    return MaterialApp.router(
      onGenerateTitle: (context) => AppLocalizations.of(context).appTitle,
      routerConfig: ref.watch(routerProvider),
      locale: locale,
      supportedLocales: const [Locale('en'), Locale('ar')],
      localizationsDelegates: const [
        AppLocalizations.delegate,
        GlobalMaterialLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
      ],
      themeMode: themeMode,
      theme: buildTheme(brightness: Brightness.light, locale: locale),
      darkTheme: buildTheme(brightness: Brightness.dark, locale: locale),
      debugShowCheckedModeBanner: false,
      builder: (context, child) => CallbackShortcuts(
        bindings: {
          const SingleActivator(LogicalKeyboardKey.keyN, control: true): () =>
              ref.read(routerProvider).go(AppRoutes.sell),
          const SingleActivator(LogicalKeyboardKey.keyF, control: true): () =>
              ref.read(routerProvider).go(AppRoutes.stock),
          const SingleActivator(LogicalKeyboardKey.f5): () => ref
            ..invalidate(dashboardProvider)
            ..invalidate(stockListProvider)
            ..invalidate(clientListProvider)
            ..invalidate(auditLogsProvider),
          const SingleActivator(LogicalKeyboardKey.keyL, control: true): () {
            ref.read(authControllerProvider.notifier).logout();
            ref.read(routerProvider).go(AppRoutes.login);
          },
          const SingleActivator(LogicalKeyboardKey.escape): () {
            // Closes the top-most dialog/route; the router owns the back stack.
            final router = ref.read(routerProvider);
            if (router.canPop()) {
              router.pop();
            }
          },
        },
        child: Focus(autofocus: true, child: child ?? const SizedBox.shrink()),
      ),
    );
  }
}
