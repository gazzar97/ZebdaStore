import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../domain/catalog.dart';
import 'product_card_view.dart';

/// Sliver grid of [columns] equal columns whose rows take the height of
/// their tallest cell, so cards never overflow at large text scales (a
/// fixed `childAspectRatio` would clip at text scale 2.0).
class SliverRowGrid extends StatelessWidget {
  const SliverRowGrid({
    required this.itemCount,
    required this.itemBuilder,
    this.columns = 2,
    this.spacing = AppSpacing.space3,
    super.key,
  });

  final int itemCount;
  final IndexedWidgetBuilder itemBuilder;
  final int columns;
  final double spacing;

  @override
  Widget build(BuildContext context) {
    final rows = (itemCount + columns - 1) ~/ columns;
    return SliverList.separated(
      itemCount: rows,
      separatorBuilder: (_, _) => SizedBox(height: spacing),
      itemBuilder: (context, row) => IntrinsicHeight(
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          spacing: spacing,
          children: [
            for (var c = 0; c < columns; c++)
              Expanded(
                child: row * columns + c < itemCount
                    ? itemBuilder(context, row * columns + c)
                    : const SizedBox.shrink(),
              ),
          ],
        ),
      ),
    );
  }
}

/// 2-column product grid (M06, M07).
class ProductGrid extends StatelessWidget {
  const ProductGrid({required this.products, required this.onOpen, super.key});

  final List<ProductCard> products;
  final ValueChanged<ProductCard> onOpen;

  @override
  Widget build(BuildContext context) => SliverRowGrid(
    itemCount: products.length,
    itemBuilder: (context, index) => ProductCardView(
      product: products[index],
      onTap: () => onOpen(products[index]),
    ),
  );
}
