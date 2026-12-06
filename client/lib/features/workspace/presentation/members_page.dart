import 'package:data_table_2/data_table_2.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../../auth/data/auth_api.dart';
import '../../auth/domain/auth_models.dart';
import '../../auth/presentation/auth_error_text.dart';

/// S13 Members and Approvals (FR-AUTH-4, FR-AUTH-5): pending requests first, then the members table.
class MembersPage extends ConsumerStatefulWidget {
  const MembersPage({super.key});

  @override
  ConsumerState<MembersPage> createState() => _MembersPageState();
}

class _MembersPageState extends ConsumerState<MembersPage> {
  bool _loading = true;
  String? _errorKey;
  List<AppUser> _pending = const [];
  List<AppUser> _active = const [];
  String? _busyUserId;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _errorKey = null;
    });

    final api = ref.read(authApiProvider);
    try {
      final pending = await api.listMembers(status: 'Pending');
      final active = await api.listMembers(status: 'Active');
      if (!mounted) return;
      setState(() {
        _pending = pending;
        _active = active;
        _loading = false;
      });
    } on ApiException catch (error) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        _errorKey = authErrorKey(error);
      });
    }
  }

  Future<void> _approve(AppUser user, UserRole role) async {
    setState(() => _busyUserId = user.id);
    try {
      await ref.read(authApiProvider).approve(user.id, role);
      await _load();
    } on ApiException catch (error) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text(authErrorText(AppLocalizations.of(context), authErrorKey(error)))),
        );
      }
    } finally {
      if (mounted) setState(() => _busyUserId = null);
    }
  }

  /// The admin gives a member the Cashier role (sell only) or any other non-host role.
  Future<void> _changeRole(AppUser user, UserRole role) async {
    setState(() => _busyUserId = user.id);
    try {
      await ref.read(authApiProvider).updateMember(user.id, role: role);
      await _load();
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(AppLocalizations.of(context).roleUpdated)));
      }
    } on ApiException catch (error) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(error.message)));
      }
    } finally {
      if (mounted) setState(() => _busyUserId = null);
    }
  }

  Future<void> _addMember() async {
    final created = await showDialog<bool>(context: context, builder: (_) => const _AddMemberDialog());
    if (created == true) await _load();
  }

  Future<void> _reject(AppUser user) async {
    setState(() => _busyUserId = user.id);
    try {
      await ref.read(authApiProvider).reject(user.id, null);
      await _load();
    } on ApiException catch (error) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text(authErrorText(AppLocalizations.of(context), authErrorKey(error)))),
        );
      }
    } finally {
      if (mounted) setState(() => _busyUserId = null);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);

    if (_errorKey != null) {
      return ErrorState(
        message: authErrorText(t, _errorKey),
        onRetry: _load,
        retryLabel: t.retry,
      );
    }

    if (_loading) {
      return const Padding(padding: EdgeInsets.all(AppSpacing.lg), child: LoadingSkeleton());
    }

    return SingleChildScrollView(
      padding: const EdgeInsets.all(AppSpacing.lg),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              Expanded(child: Text(t.membersAndApprovals, style: theme.textTheme.headlineMedium)),
              FilledButton.icon(
                onPressed: _addMember,
                icon: const Icon(Icons.person_add_alt_1_outlined),
                label: Text(t.addMember),
              ),
            ],
          ),
          const SizedBox(height: AppSpacing.lg),
          Card(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.md),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Text(t.pendingRequests, style: theme.textTheme.titleLarge),
                  const SizedBox(height: AppSpacing.md),
                  if (_pending.isEmpty)
                    EmptyState(message: t.noPendingRequests, icon: Icons.done_all_outlined)
                  else
                    ..._pending.map((user) => _PendingRequestTile(
                          user: user,
                          busy: _busyUserId == user.id,
                          onApprove: (role) => _approve(user, role),
                          onReject: () => _reject(user),
                        )),
                ],
              ),
            ),
          ),
          const SizedBox(height: AppSpacing.lg),
          Card(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.md),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Text(t.activeMembers, style: theme.textTheme.titleLarge),
                  const SizedBox(height: AppSpacing.md),
                  SizedBox(
                    height: 60.0 * (_active.length + 1).clamp(2, 10),
                    child: DataTable2(
                      columnSpacing: AppSpacing.md,
                      horizontalMargin: 0,
                      minWidth: 600,
                      columns: [
                        DataColumn2(label: Text(t.clientName), size: ColumnSize.L),
                        DataColumn2(label: Text(t.email), size: ColumnSize.L),
                        DataColumn2(label: Text(t.role), size: ColumnSize.S),
                      ],
                      rows: _active
                          .map(
                            (user) => DataRow2(cells: [
                              DataCell(Text(user.fullName)),
                              DataCell(Text(user.email)),
                              DataCell(
                                user.role == UserRole.host
                                    ? Text(_roleLabel(t, user.role))
                                    : DropdownButton<UserRole>(
                                        value: user.role,
                                        underline: const SizedBox.shrink(),
                                        onChanged: _busyUserId == user.id
                                            ? null
                                            : (role) {
                                                if (role != null && role != user.role) _changeRole(user, role);
                                              },
                                        items: [
                                          for (final role in const [UserRole.admin, UserRole.staff, UserRole.cashier])
                                            DropdownMenuItem(value: role, child: Text(_roleLabel(t, role))),
                                        ],
                                      ),
                              ),
                            ]),
                          )
                          .toList(growable: false),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }

  static String _roleLabel(AppLocalizations t, UserRole role) => switch (role) {
        UserRole.host => t.roleHost,
        UserRole.admin => t.roleAdmin,
        UserRole.staff => t.roleStaff,
        UserRole.cashier => t.roleCashier,
      };
}

class _PendingRequestTile extends StatefulWidget {
  const _PendingRequestTile({
    required this.user,
    required this.busy,
    required this.onApprove,
    required this.onReject,
  });

  final AppUser user;
  final bool busy;
  final ValueChanged<UserRole> onApprove;
  final VoidCallback onReject;

  @override
  State<_PendingRequestTile> createState() => _PendingRequestTileState();
}

class _PendingRequestTileState extends State<_PendingRequestTile> {
  UserRole _selectedRole = UserRole.staff;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);

    return Container(
      margin: const EdgeInsets.only(bottom: AppSpacing.sm),
      padding: const EdgeInsets.all(AppSpacing.md),
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(AppSpacing.radiusCard),
        border: Border.all(color: theme.dividerColor),
      ),
      child: Row(
        children: [
          CircleAvatar(
            child: Text(
              widget.user.fullName.isEmpty ? '?' : widget.user.fullName.substring(0, 1).toUpperCase(),
            ),
          ),
          const SizedBox(width: AppSpacing.md),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(widget.user.fullName, style: theme.textTheme.bodyLarge),
                Text(widget.user.email, style: theme.textTheme.bodyMedium),
              ],
            ),
          ),
          DropdownButton<UserRole>(
            value: _selectedRole,
            onChanged: widget.busy
                ? null
                : (role) {
                    if (role != null) setState(() => _selectedRole = role);
                  },
            items: [
              DropdownMenuItem(value: UserRole.cashier, child: Text(t.roleCashier)),
              DropdownMenuItem(value: UserRole.staff, child: Text(t.roleStaff)),
              DropdownMenuItem(value: UserRole.admin, child: Text(t.roleAdmin)),
            ],
          ),
          const SizedBox(width: AppSpacing.md),
          FilledButton(
            onPressed: widget.busy ? null : () => widget.onApprove(_selectedRole),
            child: Text(t.approve),
          ),
          const SizedBox(width: AppSpacing.sm),
          OutlinedButton(
            onPressed: widget.busy ? null : widget.onReject,
            child: Text(t.reject),
          ),
        ],
      ),
    );
  }
}

/// Creates an active member directly (for example a cashier account) without an access request.
class _AddMemberDialog extends ConsumerStatefulWidget {
  const _AddMemberDialog();

  @override
  ConsumerState<_AddMemberDialog> createState() => _AddMemberDialogState();
}

class _AddMemberDialogState extends ConsumerState<_AddMemberDialog> {
  final _formKey = GlobalKey<FormState>();
  final _name = TextEditingController();
  final _email = TextEditingController();
  final _password = TextEditingController();
  UserRole _role = UserRole.cashier;
  bool _saving = false;
  String? _error;

  @override
  void dispose() {
    _name.dispose();
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    if (!(_formKey.currentState?.validate() ?? false)) return;
    setState(() {
      _saving = true;
      _error = null;
    });
    try {
      await ref.read(authApiProvider).createMember(
            fullName: _name.text.trim(),
            email: _email.text.trim(),
            password: _password.text,
            role: _role,
          );
      if (mounted) Navigator.of(context).pop(true);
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
    String? required(String? value) => (value == null || value.trim().isEmpty) ? t.fieldRequired : null;

    return AlertDialog(
      title: Text(t.addMember),
      content: SizedBox(
        width: 460,
        child: Form(
          key: _formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              if (_error != null) ...[
                InlineErrorBanner(message: _error!),
                const SizedBox(height: AppSpacing.md),
              ],
              AppTextField(label: t.fullName, controller: _name, validator: required),
              const SizedBox(height: AppSpacing.md),
              AppTextField(label: t.email, controller: _email, validator: required),
              const SizedBox(height: AppSpacing.md),
              AppTextField(
                label: t.password,
                controller: _password,
                obscureText: true,
                validator: (value) => (value == null || value.length < 8) ? t.passwordTooShort : null,
              ),
              const SizedBox(height: AppSpacing.md),
              DropdownButtonFormField<UserRole>(
                initialValue: _role,
                decoration: InputDecoration(labelText: t.role),
                items: [
                  DropdownMenuItem(value: UserRole.cashier, child: Text(t.roleCashier)),
                  DropdownMenuItem(value: UserRole.staff, child: Text(t.roleStaff)),
                  DropdownMenuItem(value: UserRole.admin, child: Text(t.roleAdmin)),
                ],
                onChanged: (value) => setState(() => _role = value ?? UserRole.cashier),
              ),
            ],
          ),
        ),
      ),
      actions: [
        TextButton(onPressed: _saving ? null : () => Navigator.of(context).pop(false), child: Text(t.cancel)),
        FilledButton(onPressed: _saving ? null : _save, child: Text(t.save)),
      ],
    );
  }
}
