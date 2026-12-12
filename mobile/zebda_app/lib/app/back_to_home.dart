import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import 'routes.dart';

/// Back for screens that may be opened by a deep link with nothing below
/// them (e.g. `/products/<id>`): pops when possible, else goes home.
void popOrGoHome(BuildContext context) {
  if (context.canPop()) {
    context.pop();
  } else {
    context.go(AppRoutes.home);
  }
}

/// App-bar back button using [popOrGoHome] (Material's localised tooltip).
class BackToHomeButton extends StatelessWidget {
  const BackToHomeButton({super.key});

  @override
  Widget build(BuildContext context) =>
      BackButton(onPressed: () => popOrGoHome(context));
}

/// Makes the system back gesture go home instead of leaving the app when
/// the screen is the only page (deep link).
class BackToHomeScope extends StatelessWidget {
  const BackToHomeScope({required this.child, super.key});

  final Widget child;

  @override
  Widget build(BuildContext context) => PopScope(
    canPop: context.canPop(),
    onPopInvokedWithResult: (didPop, _) {
      if (!didPop) {
        context.go(AppRoutes.home);
      }
    },
    child: child,
  );
}
