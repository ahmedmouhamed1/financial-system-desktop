import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/router.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../core/widgets/language_switcher.dart';
import '../../../l10n/app_localizations.dart';
import '../application/auth_controller.dart';
import '../domain/auth_models.dart';
import 'auth_error_text.dart';

/// S3 Request Access / Pending (FR-AUTH-3): submit a request, then show the waiting state.
class RequestAccessPage extends ConsumerStatefulWidget {
  const RequestAccessPage({super.key});

  @override
  ConsumerState<RequestAccessPage> createState() => _RequestAccessPageState();
}

class _RequestAccessPageState extends ConsumerState<RequestAccessPage> {
  final _formKey = GlobalKey<FormState>();
  final _code = TextEditingController();
  final _fullName = TextEditingController();
  final _email = TextEditingController();
  final _password = TextEditingController();
  AccessRequestResult? _submitted;

  @override
  void dispose() {
    _code.dispose();
    _fullName.dispose();
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (!(_formKey.currentState?.validate() ?? false)) {
      return;
    }

    final result = await ref.read(authControllerProvider.notifier).requestAccess(
          workspaceCode: _code.text.trim(),
          fullName: _fullName.text.trim(),
          email: _email.text.trim(),
          password: _password.text,
        );

    if (result != null && mounted) {
      setState(() => _submitted = result);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final authState = ref.watch(authControllerProvider);

    return Scaffold(
      body: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 460),
          child: Card(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.xl),
              child: _submitted != null ? _buildPendingState(t, theme) : _buildForm(t, authState),
            ),
          ),
        ),
      ),
    );
  }

  Widget _buildForm(AppLocalizations t, AuthState authState) {
    return Form(
      key: _formKey,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              Expanded(child: Text(t.requestAccess, style: Theme.of(context).textTheme.headlineMedium)),
              const LanguageSwitcher(),
            ],
          ),
          const SizedBox(height: AppSpacing.xl),
          if (authState.errorKey != null) ...[
            InlineErrorBanner(message: authErrorText(t, authState.errorKey)),
            const SizedBox(height: AppSpacing.md),
          ],
          AppTextField(
            label: t.workspaceCode,
            controller: _code,
            autofocus: true,
            validator: (value) => (value == null || value.trim().isEmpty) ? t.fieldRequired : null,
          ),
          const SizedBox(height: AppSpacing.md),
          AppTextField(
            label: t.fullName,
            controller: _fullName,
            validator: (value) => (value == null || value.trim().isEmpty) ? t.fieldRequired : null,
          ),
          const SizedBox(height: AppSpacing.md),
          AppTextField(
            label: t.email,
            controller: _email,
            keyboardType: TextInputType.emailAddress,
            validator: (value) => (value == null || value.trim().isEmpty) ? t.fieldRequired : null,
          ),
          const SizedBox(height: AppSpacing.md),
          AppTextField(
            label: t.password,
            controller: _password,
            obscureText: true,
            validator: (value) => (value == null || value.length < 8) ? t.passwordTooShort : null,
          ),
          const SizedBox(height: AppSpacing.xl),
          PrimaryButton(label: t.requestAccess, loading: authState.busy, onPressed: _submit),
          const SizedBox(height: AppSpacing.md),
          TextButton(
            onPressed: () => context.go(AppRoutes.login),
            child: Text(t.backToLogin),
          ),
        ],
      ),
    );
  }

  Widget _buildPendingState(AppLocalizations t, ThemeData theme) {
    return Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        const Icon(Icons.hourglass_top_rounded, size: 56, color: AppColors.warning),
        const SizedBox(height: AppSpacing.lg),
        Text(t.requestSentTitle, style: theme.textTheme.headlineMedium, textAlign: TextAlign.center),
        const SizedBox(height: AppSpacing.sm),
        Text(
          t.requestSentBody(_submitted?.workspaceName ?? ''),
          style: theme.textTheme.bodyLarge,
          textAlign: TextAlign.center,
        ),
        const SizedBox(height: AppSpacing.xl),
        PrimaryButton(
          label: t.backToLogin,
          onPressed: () => context.go(AppRoutes.login),
        ),
      ],
    );
  }
}
