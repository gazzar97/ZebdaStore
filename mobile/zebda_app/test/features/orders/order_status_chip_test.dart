import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/app/theme/app_theme.dart';
import 'package:zebda_app/app/theme/zebda_colors.dart';
import 'package:zebda_app/features/orders/domain/orders.dart';
import 'package:zebda_app/features/orders/presentation/widgets/order_status_chip.dart';
import 'package:zebda_app/l10n/gen/app_localizations.dart';

/// Baseline / 09 A05: every status is icon + text in its role colour; the
/// domain `unknown` renders a neutral «حالة غير معروفة» chip (C2-1).
void main() {
  Future<BuildContext> pumpChip(WidgetTester tester, OrderStatus status) async {
    await tester.pumpWidget(
      MaterialApp(
        locale: const Locale('ar'),
        supportedLocales: AppLocalizations.supportedLocales,
        localizationsDelegates: AppLocalizations.localizationsDelegates,
        theme: AppTheme.light(),
        home: Scaffold(
          body: Center(child: OrderStatusChip(status: status)),
        ),
      ),
    );
    await tester.pumpAndSettle();
    return tester.element(find.byType(OrderStatusChip));
  }

  final expected = <OrderStatus, (String, IconData, String)>{
    OrderStatus.pending: ('في انتظار التأكيد', Icons.schedule, 'warning'),
    OrderStatus.confirmed: ('تم التأكيد', Icons.check_circle_outline, 'info'),
    OrderStatus.preparing: ('جاري التحضير', Icons.inventory_2, 'info'),
    OrderStatus.outForDelivery: ('في الطريق', Icons.local_shipping, 'info'),
    OrderStatus.delivered: ('تم التوصيل', Icons.check_circle, 'success'),
    OrderStatus.cancelled: ('ملغي', Icons.cancel, 'error'),
    OrderStatus.returned: ('مرتجع', Icons.assignment_return, 'error'),
    OrderStatus.unknown: ('حالة غير معروفة', Icons.help_outline, 'neutral'),
  };

  test('every domain status is covered', () {
    expect(expected.keys, unorderedEquals(OrderStatus.values));
  });

  for (final MapEntry(key: status, value: (label, icon, role))
      in expected.entries) {
    testWidgets('${status.name}: «$label», $icon, $role role', (tester) async {
      final context = await pumpChip(tester, status);
      final scheme = Theme.of(context).colorScheme;
      final zebda = ZebdaColors.of(context);
      final (container, onContainer) = switch (role) {
        'warning' => (zebda.warningContainer, zebda.onWarningContainer),
        'info' => (zebda.infoContainer, zebda.onInfoContainer),
        'success' => (zebda.successContainer, zebda.onSuccessContainer),
        'error' => (scheme.errorContainer, scheme.onErrorContainer),
        _ => (scheme.surfaceContainerHighest, scheme.onSurfaceVariant),
      };

      expect(find.text(label), findsOneWidget);
      final iconWidget = tester.widget<Icon>(find.byIcon(icon));
      expect(iconWidget.color, onContainer);
      expect(tester.widget<Text>(find.text(label)).style?.color, onContainer);
      final box = tester.widget<Container>(
        find.byKey(Key('order-status-${status.name}')),
      );
      expect((box.decoration! as BoxDecoration).color, container);
    });
  }
}
