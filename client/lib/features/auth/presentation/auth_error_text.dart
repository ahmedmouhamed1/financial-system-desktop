import '../../../l10n/app_localizations.dart';

/// Maps the localization keys produced by [authErrorKey] to ARB strings.
/// Using keys instead of messages keeps every screen translation-driven (Section 9.1).
String authErrorText(AppLocalizations t, String? key) => switch (key) {
      'errorInvalidCredentials' => t.errorInvalidCredentials,
      'pendingApproval' => t.pendingApproval,
      'errorRejected' => t.errorRejected,
      'errorDisabled' => t.errorDisabled,
      'errorLocked' => t.errorLocked,
      'errorEmailUsed' => t.errorEmailUsed,
      'errorWorkspaceNotFound' => t.errorWorkspaceNotFound,
      'errorValidation' => t.errorValidation,
      'networkError' => t.networkError,
      null => '',
      _ => t.errorUnexpected,
    };
