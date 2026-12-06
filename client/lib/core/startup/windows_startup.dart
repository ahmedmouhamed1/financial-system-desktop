import 'dart:io';

/// "Start with Windows": the same per-user Run value the installer writes
/// (HKCU\Software\Microsoft\Windows\CurrentVersion\Run\FinancialWorkspace). Uses reg.exe, which ships
/// with Windows, so nothing is downloaded and no admin rights are needed.
abstract final class WindowsStartup {
  static const _key = r'HKCU\Software\Microsoft\Windows\CurrentVersion\Run';
  static const _value = 'FinancialWorkspace';

  static Future<bool> isEnabled() async {
    if (!Platform.isWindows) return false;
    final result = await Process.run('reg', ['query', _key, '/v', _value]);
    return result.exitCode == 0;
  }

  static Future<void> setEnabled(bool enabled) async {
    if (!Platform.isWindows) return;
    final result = enabled
        ? await Process.run('reg', ['add', _key, '/v', _value, '/t', 'REG_SZ', '/d', '"${Platform.resolvedExecutable}"', '/f'])
        : await Process.run('reg', ['delete', _key, '/v', _value, '/f']);
    if (result.exitCode != 0) {
      throw ProcessException('reg', const [], '${result.stderr}'.trim(), result.exitCode);
    }
  }
}
