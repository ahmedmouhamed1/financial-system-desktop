import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/router.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/auth/token_store.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../core/widgets/language_switcher.dart';
import '../../../l10n/app_localizations.dart';
import '../application/auth_controller.dart';
import 'auth_error_text.dart';

/// S2 Login (FR-AUTH-2, FR-AUTH-7): workspace code, email, password, request-access link.
class LoginPage extends ConsumerStatefulWidget {
  const LoginPage({super.key});

  @override
  ConsumerState<LoginPage> createState() => _LoginPageState();
}

class _LoginPageState extends ConsumerState<LoginPage> {
  final _formKey = GlobalKey<FormState>();
  final _codeController = TextEditingController();
  final _emailController = TextEditingController();
  final _passwordController = TextEditingController();
  bool _obscure = true;

  @override
  void initState() {
    super.initState();
    _restoreRememberedCode();
  }

  Future<void> _restoreRememberedCode() async {
    final remembered = await ref.read(tokenStoreProvider).readRememberedWorkspaceCode();
    if (remembered != null && mounted) {
      setState(() => _codeController.text = remembered);
    }
  }

  @override
  void dispose() {
    _codeController.dispose();
    _emailController.dispose();
    _passwordController.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (!(_formKey.currentState?.validate() ?? false)) {
      return;
    }

    final ok = await ref.read(authControllerProvider.notifier).login(
          workspaceCode: _codeController.text.trim(),
          email: _emailController.text.trim(),
          password: _passwordController.text,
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
      body: Container(
        decoration: const BoxDecoration(
          gradient: LinearGradient(
            begin: Alignment.topLeft,
            end: Alignment.bottomRight,
            colors: [Color(0xFFF5F7FB), Color(0xFFE7EDFF)],
          ),
        ),
        alignment: Alignment.center,
        child: SingleChildScrollView(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 440),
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
                          Expanded(
                            child: Text(t.appTitle, style: theme.textTheme.headlineMedium),
                          ),
                          const LanguageSwitcher(),
                        ],
                      ),
                      const SizedBox(height: AppSpacing.xl),
                      if (authState.errorKey != null) ...[
                        InlineErrorBanner(
                          message: authErrorText(t, authState.errorKey),
                          retryLabel: t.retry,
                        ),
                        const SizedBox(height: AppSpacing.md),
                      ],
                      AppTextField(
                        label: t.workspaceCode,
                        controller: _codeController,
                        autofocus: true,
                        validator: (value) => (value == null || value.trim().isEmpty) ? t.fieldRequired : null,
                      ),
                      const SizedBox(height: AppSpacing.md),
                      AppTextField(
                        label: t.email,
                        controller: _emailController,
                        keyboardType: TextInputType.emailAddress,
                        validator: (value) => (value == null || value.trim().isEmpty) ? t.fieldRequired : null,
                      ),
                      const SizedBox(height: AppSpacing.md),
                      AppTextField(
                        label: t.password,
                        controller: _passwordController,
                        obscureText: _obscure,
                        validator: (value) => (value == null || value.isEmpty) ? t.fieldRequired : null,
                        onSubmitted: (_) => _submit(),
                      ),
                      const SizedBox(height: AppSpacing.xl),
                      PrimaryButton(
                        label: t.login,
                        loading: authState.busy,
                        onPressed: _submit,
                      ),
                      const SizedBox(height: AppSpacing.md),
                      Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          TextButton(
                            onPressed: () => context.go(AppRoutes.requestAccess),
                            child: Text(t.requestAccess),
                          ),
                          TextButton(
                            onPressed: () => context.go(AppRoutes.createWorkspace),
                            child: Text(t.createWorkspace),
                          ),
                        ],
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
