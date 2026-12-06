import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../core/api_client.dart';

/// Active UI language. Switching updates MaterialApp immediately and therefore flips the whole
/// layout direction (Section 9.1).
final localeProvider = StateProvider<Locale>((ref) => const Locale('en'));

/// Light/dark selection (FR-SET).
final themeModeProvider = StateProvider<ThemeMode>((ref) => ThemeMode.light);

/// Shared Dio instance; the API client attaches auth and language headers per request.
final dioProvider = Provider<Dio>((ref) => Dio());

/// Convenience for non-widget code that needs "en"/"ar".
final activeLanguageCodeProvider = Provider<String>(
  (ref) => ref.watch(localeProvider).languageCode,
);

/// True while the API health probe is in flight; the shell shows a localized error with Retry when false.
final healthCheckProvider = FutureProvider<bool>((ref) async {
  final client = ref.watch(apiClientProvider);
  return client.isHealthy();
});
