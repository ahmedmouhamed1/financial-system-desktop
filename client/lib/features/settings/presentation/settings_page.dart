import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/providers.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../../auth/application/auth_controller.dart';
import '../../dashboard/data/reports_api.dart';
import '../../dashboard/domain/dashboard_models.dart';

/// S14 Settings (FR-SET): language, theme, currency, date format, low-stock default, staff override, digits.
class SettingsPage extends ConsumerWidget {
  const SettingsPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = AppLocalizations.of(context);
    final settings = ref.watch(workspaceSettingsProvider);
    final role = ref.watch(authControllerProvider).user?.role;
    final canEdit = role?.canManageUsers ?? false;

    return settings.when(
      loading: () => const Padding(padding: EdgeInsets.all(AppSpacing.lg), child: LoadingSkeleton(rows: 4)),
      error: (error, _) => ErrorState(
        message: error is ApiException ? error.message : error.toString(),
        onRetry: () => ref.invalidate(workspaceSettingsProvider),
        retryLabel: t.retry,
      ),
      data: (data) => SettingsForm(key: ValueKey(data.language + data.currencyCode), initial: data, canEdit: canEdit),
    );
  }
}

class SettingsForm extends ConsumerStatefulWidget {
  const SettingsForm({super.key, required this.initial, required this.canEdit});

  final WorkspaceSettings initial;
  final bool canEdit;

  @override
  ConsumerState<SettingsForm> createState() => _SettingsFormState();
}

class _SettingsFormState extends ConsumerState<SettingsForm> {
  late String _language;
  late String _theme;
  late bool _allowStaffPriceOverride;
  late bool _useArabicIndicDigits;
  late final TextEditingController _currencyCode;
  late final TextEditingController _currencySymbol;
  late final TextEditingController _dateFormat;
  late final TextEditingController _lowStockDefault;
  bool _saving = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _language = widget.initial.language;
    _theme = widget.initial.theme;
    _allowStaffPriceOverride = widget.initial.allowStaffPriceOverride;
    _useArabicIndicDigits = widget.initial.useArabicIndicDigits;
    _currencyCode = TextEditingController(text: widget.initial.currencyCode);
    _currencySymbol = TextEditingController(text: widget.initial.currencySymbol);
    _dateFormat = TextEditingController(text: widget.initial.dateFormat);
    _lowStockDefault = TextEditingController(text: widget.initial.defaultLowStockThreshold.toStringAsFixed(0));
  }

  @override
  void dispose() {
    _currencyCode.dispose();
    _currencySymbol.dispose();
    _dateFormat.dispose();
    _lowStockDefault.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    setState(() {
      _saving = true;
      _error = null;
    });

    try {
      await ref.read(reportsApiProvider).updateSettings({
        'language': _language,
        'theme': _theme,
        'currencyCode': _currencyCode.text.trim(),
        'currencySymbol': _currencySymbol.text.trim(),
        'dateFormat': _dateFormat.text.trim(),
        'defaultLowStockThreshold': _lowStockDefault.text.trim(),
        'allowStaffPriceOverride': _allowStaffPriceOverride,
        'useArabicIndicDigits': _useArabicIndicDigits,
      });

      // FR-SET: language and theme switch immediately.
      ref.read(localeProvider.notifier).state = Locale(_language);
      ref.read(themeModeProvider.notifier).state = _theme == 'dark' ? ThemeMode.dark : ThemeMode.light;
      NumberFormatPrefs.arabicIndicDigits = _useArabicIndicDigits;
      ref.invalidate(workspaceSettingsProvider);

      setState(() => _saving = false);
    } on ApiException catch (error) {
      setState(() {
        _saving = false;
        _error = error.message;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);

    return SingleChildScrollView(
      padding: const EdgeInsets.all(AppSpacing.lg),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(t.settings, style: theme.textTheme.headlineMedium),
          const SizedBox(height: AppSpacing.lg),
          if (_error != null) ...[
            InlineErrorBanner(message: _error!),
            const SizedBox(height: AppSpacing.md),
          ],
          Card(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.md),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    children: [
                      Expanded(
                        child: DropdownButtonFormField<String>(
                          initialValue: _language,
                          decoration: InputDecoration(labelText: t.language),
                          items: [
                            DropdownMenuItem(value: 'en', child: Text('English')),
                            DropdownMenuItem(value: 'ar', child: Text('العربية')),
                          ],
                          onChanged: widget.canEdit ? (value) => setState(() => _language = value ?? 'en') : null,
                        ),
                      ),
                      const SizedBox(width: AppSpacing.md),
                      Expanded(
                        child: DropdownButtonFormField<String>(
                          initialValue: _theme,
                          decoration: InputDecoration(labelText: t.theme),
                          items: [
                            DropdownMenuItem(value: 'light', child: Text(t.light)),
                            DropdownMenuItem(value: 'dark', child: Text(t.dark)),
                          ],
                          onChanged: widget.canEdit ? (value) => setState(() => _theme = value ?? 'light') : null,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: AppSpacing.md),
                  Row(
                    children: [
                      Expanded(child: AppTextField(label: t.currency, controller: _currencyCode, enabled: widget.canEdit)),
                      const SizedBox(width: AppSpacing.md),
                      Expanded(child: AppTextField(label: t.currencySymbol, controller: _currencySymbol, enabled: widget.canEdit)),
                      const SizedBox(width: AppSpacing.md),
                      Expanded(child: AppTextField(label: t.dateFormat, controller: _dateFormat, enabled: widget.canEdit)),
                    ],
                  ),
                  const SizedBox(height: AppSpacing.md),
                  Row(
                    children: [
                      Expanded(
                        child: AppTextField(
                          label: t.lowStockThreshold,
                          controller: _lowStockDefault,
                          keyboardType: TextInputType.number,
                          enabled: widget.canEdit,
                        ),
                      ),
                      const SizedBox(width: AppSpacing.md),
                      Expanded(
                        child: SwitchListTile(
                          value: _allowStaffPriceOverride,
                          onChanged: widget.canEdit
                              ? (value) => setState(() => _allowStaffPriceOverride = value)
                              : null,
                          title: Text(t.allowStaffPriceOverride),
                          contentPadding: EdgeInsets.zero,
                        ),
                      ),
                      const SizedBox(width: AppSpacing.md),
                      Expanded(
                        child: SwitchListTile(
                          value: _useArabicIndicDigits,
                          onChanged: widget.canEdit
                              ? (value) => setState(() => _useArabicIndicDigits = value)
                              : null,
                          title: Text(t.arabicIndicDigits),
                          contentPadding: EdgeInsets.zero,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: AppSpacing.lg),
                  Row(
                    mainAxisAlignment: MainAxisAlignment.end,
                    children: [
                      PrimaryButton(
                        label: t.save,
                        loading: _saving,
                        onPressed: widget.canEdit ? _save : null,
                      ),
                    ],
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}
