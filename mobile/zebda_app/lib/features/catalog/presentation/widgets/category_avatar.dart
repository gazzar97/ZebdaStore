import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../core/ui/zebda_network_image.dart';
import '../../domain/catalog.dart';

/// A category: circular image (`size.categoryAvatar`) with the name below;
/// one tap target.
class CategoryAvatar extends StatelessWidget {
  const CategoryAvatar({
    required this.category,
    required this.onTap,
    super.key,
  });

  /// Width of one avatar in a horizontal strip.
  static const stripWidth = AppSizes.categoryAvatar + AppSpacing.space6;

  final Category category;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Semantics(
      key: Key('category-${category.id}'),
      button: true,
      label: category.name,
      excludeSemantics: true,
      onTap: onTap,
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(AppRadius.md),
        child: ConstrainedBox(
          constraints: const BoxConstraints(
            minHeight: AppSizes.minTouchTarget,
            minWidth: AppSizes.minTouchTarget,
          ),
          child: Padding(
            padding: const EdgeInsets.all(AppSpacing.space1),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                ClipOval(
                  child: SizedBox.square(
                    dimension: AppSizes.categoryAvatar,
                    child: ZebdaNetworkImage(url: category.imageUrl),
                  ),
                ),
                const SizedBox(height: AppSpacing.space1),
                Text(
                  category.name,
                  style: Theme.of(context).textTheme.labelMedium,
                  textAlign: TextAlign.center,
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
