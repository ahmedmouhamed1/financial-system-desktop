import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../app/providers.dart';

/// EN | AR switch (Section 14.4). Directionality flips automatically because MaterialApp's locale changes.
class LanguageSwitcher extends ConsumerWidget {
  const LanguageSwitcher({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final current = ref.watch(localeProvider).languageCode;

    return SegmentedButton<String>(
      showSelectedIcon: false,
      style: const ButtonStyle(visualDensity: VisualDensity.compact),
      segments: const [
        ButtonSegment(value: 'en', label: Text('EN')),
        ButtonSegment(value: 'ar', label: Text('AR')),
      ],
      selected: {current},
      onSelectionChanged: (selection) {
        ref.read(localeProvider.notifier).state = Locale(selection.first);
      },
    );
  }
}
