import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/router.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../core/widgets/language_switcher.dart';
import '../../../l10n/app_localizations.dart';
import '../application/auth_controller.dart';
import 'auth_error_text.dart';

/// S1 Create Workspace (FR-AUTH-1): the first run creates the workspace and its Host.
class CreateWorkspacePage extends ConsumerStatefulWidget {
  const CreateWorkspacePage({super.key});

  @override
  ConsumerState<CreateWorkspacePage> createState() => _CreateWorkspacePageState();
}

class _CreateWorkspacePageState extends ConsumerState<CreateWorkspacePage> {
  final _formKey = GlobalKey<FormState>();
  final _workspaceName = TextEditingController();
  final _fullName = TextEditingController();
  final _email = TextEditingController();
  final _password = TextEditingController();

  @override
  void dispose() {
    _workspaceName.dispose();
    _fullName.dispose();
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (!(_formKey.currentState?.validate() ?? false)) {
      return;
    }

    final ok = await ref.read(authControllerProvider.notifier).createWorkspace(
          workspaceName: _workspaceName.text.trim(),
          fullName: _fullName.text.trim(),
          email: _email.text.trim(),
          password: _password.text,
        );

    if (ok && mounted) {
      context.go(AppRoutes.shell);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final authState = ref.watch(authControllerProvider);

    return Scaffold(
      body: Center(
        child: SingleChildScrollView(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 480),
            child: Card(
              child: Padding(
                padding: const EdgeInsets.all(AppSpacing.xl),
                child: Form(
                  key: _formKey,
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Row(
                        children: [
                          Expanded(child: Text(t.createWorkspace, style: theme.textTheme.headlineMedium)),
                          const LanguageSwitcher(),
                        ],
                      ),
                      const SizedBox(height: AppSpacing.sm),
                      Text(t.createWorkspaceHint, style: theme.textTheme.bodyMedium),
                      const SizedBox(height: AppSpacing.xl),
                      if (authState.errorKey != null) ...[
                        InlineErrorBanner(message: authErrorText(t, authState.errorKey)),
                        const SizedBox(height: AppSpacing.md),
                      ],
                      AppTextField(
                        label: t.workspaceName,
                        controller: _workspaceName,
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
                        validator: (value) =>
                            (value == null || value.length < 8) ? t.passwordTooShort : null,
                      ),
                      const SizedBox(height: AppSpacing.xl),
                      PrimaryButton(label: t.save, loading: authState.busy, onPressed: _submit),
                      const SizedBox(height: AppSpacing.md),
                      TextButton(
                        onPressed: () => context.go(AppRoutes.login),
                        child: Text(t.backToLogin),
                      ),
                    ],
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
