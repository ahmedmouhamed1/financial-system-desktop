import 'dart:io';

import 'package:flutter/foundation.dart';

import 'api_client.dart';

/// Result of [LocalApiBootstrap.ensureRunning], shown to the user when the service cannot start.
enum LocalApiStatus { ready, missing, failed }

/// Starts and owns the API bundled next to the desktop client.
///
/// Installed layout: `{installRoot}/app/finance_workspace.exe` and `{installRoot}/api/FinanceApp.Api.exe`
/// (the same layout is used by `publish/local`).
///
/// The client picks a free loopback port, starts the API with `--parent-pid` so the API shuts itself down
/// when this window closes or crashes, waits until `/health` answers, and points [ApiEndpoint] at it.
/// Nothing here needs a network connection: everything runs on 127.0.0.1.
///
/// Developer runs (no bundled API next to the executable) keep using [kDefaultApiBaseUrl].
abstract final class LocalApiBootstrap {
  static Process? _process;

  static Future<LocalApiStatus> ensureRunning() async {
    if (!Platform.isWindows) return LocalApiStatus.ready;

    final apiExecutable = _bundledApi();
    if (apiExecutable == null) {
      // Developer run: the API is started separately (scripts/dev.ps1 run-api).
      return await _isHealthy(kDefaultApiBaseUrl) ? LocalApiStatus.ready : LocalApiStatus.missing;
    }

    final port = await _freeLoopbackPort();
    final baseUrl = 'http://127.0.0.1:$port';

    try {
      _process = await Process.start(
        apiExecutable.path,
        ['--urls=$baseUrl', '--parent-pid=$pid'],
        workingDirectory: apiExecutable.parent.path,
        // Detached: no console window and no pipes to break when this window closes.
        mode: ProcessStartMode.detached,
      );
    } on ProcessException catch (error) {
      debugPrint('Could not start the bundled local API: $error');
      return LocalApiStatus.failed;
    }

    // First start creates or upgrades the SQLite schema; allow up to ~20 seconds on a slow disk.
    for (var attempt = 0; attempt < 50; attempt++) {
      await Future<void>.delayed(const Duration(milliseconds: 400));
      if (await _isHealthy(baseUrl)) {
        ApiEndpoint.baseUrl = baseUrl;
        return LocalApiStatus.ready;
      }
    }

    debugPrint('The bundled local API did not become healthy during startup.');
    stop();
    return LocalApiStatus.failed;
  }

  /// Stops the API this window started. The API also stops on its own when this process exits.
  static void stop() {
    _process?.kill();
    _process = null;
  }

  static File? _bundledApi() {
    final appDirectory = File(Platform.resolvedExecutable).parent;
    final candidate = File(
      '${appDirectory.parent.path}${Platform.pathSeparator}api${Platform.pathSeparator}FinanceApp.Api.exe',
    );
    return candidate.existsSync() ? candidate : null;
  }

  static Future<int> _freeLoopbackPort() async {
    final socket = await ServerSocket.bind(InternetAddress.loopbackIPv4, 0);
    final port = socket.port;
    await socket.close();
    return port;
  }

  static Future<bool> _isHealthy(String baseUrl) async {
    final client = HttpClient()..connectionTimeout = const Duration(seconds: 1);
    try {
      final request = await client.getUrl(Uri.parse('$baseUrl/health')).timeout(const Duration(seconds: 2));
      final response = await request.close().timeout(const Duration(seconds: 2));
      await response.drain<void>();
      return response.statusCode == HttpStatus.ok;
    } on Object {
      return false;
    } finally {
      client.close(force: true);
    }
  }
}
