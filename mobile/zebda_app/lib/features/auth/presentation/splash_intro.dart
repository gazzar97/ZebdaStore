import 'package:riverpod_annotation/riverpod_annotation.dart';

part 'splash_intro.g.dart';

/// Whether the splash (M01) brand animation has built the mark once
/// (D-056). The router keeps the app on the splash until it has, so the
/// owner's mark is always seen on launch; reduced motion reports it at once.
@Riverpod(keepAlive: true)
class SplashIntro extends _$SplashIntro {
  @override
  bool build() => false;

  /// The first full build has finished (or was skipped for reduced motion).
  void done() => state = true;
}
