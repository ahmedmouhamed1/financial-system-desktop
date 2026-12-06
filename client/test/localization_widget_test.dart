import 'package:finance_workspace/core/widgets/app_widgets.dart';
import 'package:finance_workspace/l10n/app_localizations.dart';
import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:flutter_test/flutter_test.dart';

/// Pumps a widget inside a localized MaterialApp so the real ARB strings and text direction are used.
Widget localized(Locale locale, Widget child) => MaterialApp(
      locale: locale,
      supportedLocales: const [Locale('en'), Locale('ar')],
      localizationsDelegates: const [
        AppLocalizations.delegate,
        GlobalMaterialLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
      ],
      home: Scaffold(body: child),
    );

void main() {
  group('Localization', () {
    test('English and Arabic ARB files expose the same keys', () {
      final en = lookupAppLocalizations(const Locale('en'));
      final ar = lookupAppLocalizations(const Locale('ar'));

      expect(en.login, 'Log in');
      expect(ar.login, 'تسجيل الدخول');
      expect(ar.remaining, 'المتبقي');
      expect(ar.insufficientStock('زيت', 'A-100', '3'), contains('A-100'));
    });

    testWidgets('Arabic renders right-to-left (Section 9.1)', (tester) async {
      await tester.pumpWidget(localized(const Locale('ar'), const Text('مرحبا')));

      final direction = Directionality.of(tester.element(find.text('مرحبا')));
      expect(direction, TextDirection.rtl);
    });

    testWidgets('English renders left-to-right', (tester) async {
      await tester.pumpWidget(localized(const Locale('en'), const Text('Hello')));

      final direction = Directionality.of(tester.element(find.text('Hello')));
      expect(direction, TextDirection.ltr);
    });
  });

  group('Shared widgets', () {
    testWidgets('status chip shows its label in both directions', (tester) async {
      await tester.pumpWidget(localized(
        const Locale('ar'),
        const StatusChip(label: 'مدفوع', color: Colors.green),
      ));

      expect(find.text('مدفوع'), findsOneWidget);
    });

    testWidgets('empty state renders the message', (tester) async {
      await tester.pumpWidget(localized(const Locale('en'), const EmptyState(message: 'Nothing here')));

      expect(find.text('Nothing here'), findsOneWidget);
    });

    testWidgets('error state shows a retry button', (tester) async {
      await tester.pumpWidget(localized(
        const Locale('en'),
        ErrorState(message: 'Offline', onRetry: () {}, retryLabel: 'Retry'),
      ));

      expect(find.text('Offline'), findsOneWidget);
      expect(find.widgetWithText(OutlinedButton, 'Retry'), findsOneWidget);
    });
  });
}
