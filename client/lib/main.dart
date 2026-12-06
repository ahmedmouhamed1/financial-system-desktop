import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:window_manager/window_manager.dart';

import 'app/app.dart';
import 'app/theme/tokens.dart';
import 'core/local_api_bootstrap.dart';

/// Phase 1 entry point. Window behaviour from Section 17: minimum 1100x700, centred on first run.
Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final apiStatus = await LocalApiBootstrap.ensureRunning();

  await windowManager.ensureInitialized();
  const windowOptions = WindowOptions(
    size: Size(1280, 800),
    minimumSize: Size(AppSpacing.minWindowWidth, AppSpacing.minWindowHeight),
    center: true,
    title: 'Financial Workspace',
    backgroundColor: Colors.transparent,
    skipTaskbar: false,
  );

  await windowManager.waitUntilReadyToShow(windowOptions, () async {
    await windowManager.show();
    await windowManager.focus();
  });

  if (apiStatus != LocalApiStatus.ready) {
    runApp(StartupErrorApp(status: apiStatus));
    return;
  }

  runApp(const ProviderScope(child: FinanceApp()));
}

/// Shown instead of the login screen when the local service could not start, so the cashier sees a
/// clear message (in both languages) rather than a login form that silently fails.
class StartupErrorApp extends StatelessWidget {
  const StartupErrorApp({super.key, required this.status});

  final LocalApiStatus status;

  @override
  Widget build(BuildContext context) {
    final missing = status == LocalApiStatus.missing;
    return MaterialApp(
      debugShowCheckedModeBanner: false,
      home: Scaffold(
        body: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 560),
            child: Padding(
              padding: const EdgeInsets.all(32),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  const Icon(Icons.error_outline, size: 56, color: Colors.redAccent),
                  const SizedBox(height: 16),
                  Text(
                    missing
                        ? 'The local data service is not running.'
                        : 'The local data service could not start.',
                    style: Theme.of(context).textTheme.titleLarge,
                    textAlign: TextAlign.center,
                  ),
                  const SizedBox(height: 8),
                  const Text(
                    'تعذر تشغيل خدمة البيانات المحلية.',
                    textDirection: TextDirection.rtl,
                    textAlign: TextAlign.center,
                  ),
                  const SizedBox(height: 16),
                  const Text(
                    'Close the app and open it again. If this keeps happening, restart the computer or '
                    r'reinstall the app. Logs are in C:\ProgramData\FinancialWorkspace\logs.',
                    textAlign: TextAlign.center,
                  ),
                  const SizedBox(height: 24),
                  FilledButton(
                    onPressed: () => exit(0),
                    child: const Text('Close / إغلاق'),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
