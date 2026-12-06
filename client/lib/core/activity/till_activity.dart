import 'package:flutter/foundation.dart';

import '../api_client.dart';

/// Reports till events that happen only on screen (hold, resume, clear, cash drawer, reprint) so managers
/// see them in the cashier log. Fire-and-forget: a failure never blocks the cashier.
abstract final class TillActivity {
  static const held = 'SaleHeld';
  static const resumed = 'SaleResumed';
  static const cleared = 'SaleCleared';
  static const drawerOpened = 'DrawerOpened';
  static const receiptReprinted = 'ReceiptReprinted';

  static Future<void> record(ApiClient client, String action, {String? details}) async {
    try {
      await client.post('/activity', body: {'action': action, 'details': details});
    } on Object catch (error) {
      debugPrint('Could not record till activity $action: $error');
    }
  }
}
