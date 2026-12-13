import 'package:material_ui/material_ui.dart';

import '../../app/theme/app_tokens.dart';
import '../../l10n/gen/app_localizations.dart';

/// A loading placeholder box (`surfaceContainerHighest`, radius `md`).
/// Give it a size through its parent or [width]/[height].
class SkeletonBox extends StatelessWidget {
  const SkeletonBox({
    this.width,
    this.height,
    this.radius = AppRadius.md,
    super.key,
  });

  final double? width;
  final double? height;
  final double radius;

  @override
  Widget build(BuildContext context) => SizedBox(
    width: width,
    height: height,
    child: DecoratedBox(
      decoration: BoxDecoration(
        color: Theme.of(context).colorScheme.surfaceContainerHighest,
        borderRadius: BorderRadius.circular(radius),
      ),
    ),
  );
}

/// Wraps a skeleton layout: announced once as "loading", children hidden
/// from semantics.
class SkeletonScope extends StatelessWidget {
  const SkeletonScope({required this.child, super.key});

  final Widget child;

  @override
  Widget build(BuildContext context) => Semantics(
    label: AppLocalizations.of(context).loading,
    container: true,
    child: ExcludeSemantics(child: child),
  );
}
