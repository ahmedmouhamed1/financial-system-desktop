import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../app/providers.dart';
import '../../../core/money/money.dart';
import '../../../core/printing/document_archive.dart';
import '../../../core/printing/print_settings.dart';
import '../../sales/presentation/sale_receipt.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../data/client_account_api.dart';
import '../domain/client_account_models.dart';

/// S12 Record Payment (FR-CLI-4, BR-7): amount, date, method, note and an allocation preview that follows
/// the same oldest-first rule as the server.
class RecordPaymentDialog extends ConsumerStatefulWidget {
  const RecordPaymentDialog({super.key, required this.clientId, required this.clientName});

  final String clientId;
  final String clientName;

  @override
  ConsumerState<RecordPaymentDialog> createState() => _RecordPaymentDialogState();
}

class _RecordPaymentDialogState extends ConsumerState<RecordPaymentDialog> {
  final _formKey = GlobalKey<FormState>();
  final _amount = TextEditingController();
  final _note = TextEditingController();
  DateTime _date = DateTime.now();
  String _method = 'Cash';
  bool _saving = false;
  String? _error;

  @override
  void dispose() {
    _amount.dispose();
    _note.dispose();
    super.dispose();
  }

  /// BR-7 preview: apply the amount to unpaid instalments ordered by due date.
  static List<({int installment, DateTime dueDate, Money applied})> _preview(
    List<ClientScheduleItem> schedule,
    Money amount,
  ) {
    final rows = <({int installment, DateTime dueDate, Money applied})>[];
    var left = amount.minorUnits;

    final ordered = schedule.where((item) => item.outstanding.minorUnits > 0).toList()
      ..sort((a, b) => a.dueDate.compareTo(b.dueDate));

    for (final item in ordered) {
      if (left <= 0) break;
      final applied = left < item.outstanding.minorUnits ? left : item.outstanding.minorUnits;
      rows.add((installment: item.installmentNo, dueDate: item.dueDate, applied: Money.fromMinorUnits(applied)));
      left -= applied;
    }

    return rows;
  }

  Future<void> _save() async {
    if (!(_formKey.currentState?.validate() ?? false)) {
      return;
    }

    setState(() {
      _saving = true;
      _error = null;
    });

    try {
      final phone = ref.read(clientSummaryProvider(widget.clientId)).valueOrNull?.phone ?? '';
      final payment = await ref.read(clientAccountApiProvider).recordPayment(
            widget.clientId,
            amount: Money.parse(_amount.text.trim()),
            date: _date,
            method: _method,
            note: _note.text.trim().isEmpty ? null : _note.text.trim(),
          );

      ref.invalidate(clientSummaryProvider(widget.clientId));
      ref.invalidate(clientScheduleProvider(widget.clientId));
      ref.invalidate(clientLedgerProvider(widget.clientId));

      // Keep the payment receipt as InvoicesPY-000001.pdf.
      if (mounted && payment.number != null) {
        try {
          await ref.read(documentArchiveProvider).save(
                paymentReceipt(
                  payment: payment,
                  t: AppLocalizations.of(context),
                  locale: contextLocale(context),
                  language: ref.read(activeLanguageCodeProvider),
                  settings: ref.read(printSettingsProvider),
                  customerName: widget.clientName,
                  customerPhone: phone,
                ),
                payment.number!,
              );
        } on Object catch (error) {
          if (mounted) {
            ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('PDF: $error')));
          }
        }
      }

      if (mounted) Navigator.of(context).pop();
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
    final locale = contextLocale(context);
    final schedule = ref.watch(clientScheduleProvider(widget.clientId));
    final amount = Money.parse(_amount.text.isEmpty ? '0' : _amount.text);
    final rows = _preview(schedule.valueOrNull ?? const [], amount);

    return AlertDialog(
      title: Text('${t.recordPayment} · ${widget.clientName}'),
      content: SizedBox(
        width: 520,
        child: Form(
          key: _formKey,
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                if (_error != null) ...[
                  InlineErrorBanner(message: _error!),
                  const SizedBox(height: AppSpacing.md),
                ],
                Row(
                  children: [
                    Expanded(
                      child: AppTextField(
                        label: t.amount,
                        controller: _amount,
                        keyboardType: TextInputType.number,
                        autofocus: true,
                        validator: (value) {
                          final parsed = Money.parse(value ?? '0');
                          return parsed.minorUnits <= 0 ? t.fieldRequired : null;
                        },
                        onSubmitted: (_) => setState(() {}),
                      ),
                    ),
                    const SizedBox(width: AppSpacing.md),
                    Expanded(
                      child: OutlinedButton.icon(
                        onPressed: () async {
                          final picked = await showDatePicker(
                            context: context,
                            initialDate: _date,
                            firstDate: DateTime.now().subtract(const Duration(days: 365)),
                            lastDate: DateTime.now().add(const Duration(days: 365)),
                          );
                          if (picked != null) setState(() => _date = picked);
                        },
                        icon: const Icon(Icons.event_outlined, size: 18),
                        label: Text(formatDate(_date.toUtc(), locale: locale)),
                      ),
                    ),
                    const SizedBox(width: AppSpacing.md),
                    Expanded(
                      child: DropdownButtonFormField<String>(
                        initialValue: _method,
                        decoration: InputDecoration(labelText: t.paymentMethod),
                        items: [
                          DropdownMenuItem(value: 'Cash', child: Text(t.cash)),
                          DropdownMenuItem(value: 'Transfer', child: Text(t.transfer)),
                          DropdownMenuItem(value: 'Other', child: Text(t.other)),
                        ],
                        onChanged: (value) => setState(() => _method = value ?? 'Cash'),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: AppSpacing.md),
                AppTextField(label: t.note, controller: _note),
                const SizedBox(height: AppSpacing.lg),
                Text(t.allocationPreview, style: Theme.of(context).textTheme.titleLarge),
                const SizedBox(height: AppSpacing.sm),
                if (rows.isEmpty)
                  Text(t.emptyState, style: Theme.of(context).textTheme.bodyMedium)
                else
                  ...rows.map((row) => Padding(
                        padding: const EdgeInsets.symmetric(vertical: 2),
                        child: Row(
                          children: [
                            SizedBox(width: 40, child: Text('${row.installment}')),
                            Expanded(child: Text(formatDate(row.dueDate.toUtc(), locale: locale))),
                            Text(formatMoney(row.applied, locale: locale, symbol: 'EGP')),
                          ],
                        ),
                      )),
              ],
            ),
          ),
        ),
      ),
      actions: [
        TextButton(onPressed: _saving ? null : () => Navigator.of(context).pop(), child: Text(t.cancel)),
        FilledButton(
          onPressed: _saving ? null : _save,
          child: _saving
              ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2))
              : Text(t.save),
        ),
      ],
    );
  }
}
