import 'package:finance_workspace/core/format/mobile_number.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('valid Egyptian mobiles are accepted and normalized', () {
    expect(normalizeMobile('01012345678'), '01012345678');
    expect(normalizeMobile('011 9876-5432'), '01198765432');
    expect(normalizeMobile('+20 112 233 4455'), '01122334455');
    expect(normalizeMobile('00201555555555'), '01555555555');
  });

  test('anything else is rejected', () {
    expect(normalizeMobile('0101234567'), isNull); // 10 digits
    expect(normalizeMobile('021234567890'), isNull);
    expect(normalizeMobile('12345678901'), isNull);
    expect(normalizeMobile(''), isNull);
  });
}
