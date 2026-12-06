/// Customer numbers are Egyptian mobiles: 11 digits starting with 01 (010, 011, 012, 015).
/// Mirrors `Client.NormalizeMobile` on the server: "+20 1x..." and "0020 1x..." become "01x...".
String? normalizeMobile(String raw) {
  var digits = raw.replaceAll(RegExp(r'\D'), '');
  if (digits.startsWith('0020')) {
    digits = '0${digits.substring(4)}';
  } else if (digits.startsWith('20') && digits.length == 12) {
    digits = '0${digits.substring(2)}';
  }
  return RegExp(r'^01\d{9}$').hasMatch(digits) ? digits : null;
}
