import 'package:go_router/go_router.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../features/group_order/presentation/join_placeholder_screen.dart';
import '../features/server_status/presentation/server_status_screen.dart';
import 'not_found_screen.dart';
import 'routes.dart';

export 'routes.dart';

part 'router.g.dart';

@Riverpod(keepAlive: true)
GoRouter router(Ref ref) {
  final router = GoRouter(
    initialLocation: AppRoutes.home,
    routes: [
      GoRoute(
        path: AppRoutes.home,
        builder: (context, state) => const ServerStatusScreen(),
      ),
      GoRoute(
        path: AppRoutes.join,
        builder: (context, state) => JoinPlaceholderScreen(
          code: state.pathParameters[AppRoutes.joinCodeParam] ?? '',
        ),
      ),
    ],
    errorBuilder: (context, state) => const NotFoundScreen(),
  );
  ref.onDispose(router.dispose);
  return router;
}
