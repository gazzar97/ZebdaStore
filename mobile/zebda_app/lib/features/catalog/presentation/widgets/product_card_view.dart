import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../core/format/money_format.dart';
import '../../../../core/ui/price_text.dart';
import '../../../../core/ui/zebda_network_image.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../domain/catalog.dart';
import 'catalog_labels.dart';
import 'stock_status_label.dart';

/// A product card (listings, home strips): main image, the first promotion
/// badge (P3), name (2 lines), price, "multiple sizes" and the stock status
/// when not `Available`. The whole card is one tap target labelled with
/// the name and the price.
///
/// (Named `ProductCardView` because `ProductCard` is the domain model.)
class ProductCardView extends StatelessWidget {
  const ProductCardView({
    required this.product,
    required this.onTap,
    super.key,
  });

  final ProductCard product;
  final VoidCallback onTap;

  /// Name and displayed price, then «multiple sizes» when the product has
  /// several variants, then the stock status when it is not `Available`,
  /// then the first promotion badge.
  static String semanticsLabel(AppLocalizations l10n, ProductCard product) {
    var label = l10n.productCardSemantics(
      product.name,
      formatMoney(product.fromSalePrice ?? product.fromPrice, l10n),
    );
    if (product.hasMultipleVariants) {
      label = l10n.semanticsAppend(label, l10n.multipleSizes);
    }
    if (product.availability != StockStatus.available) {
      label = l10n.semanticsAppend(label, product.availability.label(l10n));
    }
    if (product.promotionBadges.isNotEmpty) {
      label = l10n.semanticsAppend(label, product.promotionBadges.first);
    }
    return label;
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    return Semantics(
      key: Key('product-card-${product.id}'),
      button: true,
      label: semanticsLabel(l10n, product),
      excludeSemantics: true,
      onTap: onTap,
      child: Card(
        margin: EdgeInsets.zero,
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: onTap,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            mainAxisSize: MainAxisSize.min,
            children: [
              AspectRatio(
                aspectRatio: 1,
                child: ZebdaNetworkImage(url: product.imageUrl),
              ),
              Padding(
                padding: const EdgeInsets.all(AppSpacing.space2),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  mainAxisSize: MainAxisSize.min,
                  spacing: AppSpacing.space1,
                  children: [
                    if (product.promotionBadges.isNotEmpty)
                      PromotionBadgeLabel(text: product.promotionBadges.first),
                    Text(
                      product.name,
                      style: theme.textTheme.bodyMedium,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                    PriceText(
                      price: product.fromPrice,
                      salePrice: product.fromSalePrice,
                    ),
                    if (product.hasMultipleVariants)
                      Text(
                        l10n.multipleSizes,
                        key: const Key('product-card-multiple'),
                        style: theme.textTheme.labelSmall?.copyWith(
                          color: theme.colorScheme.onSurfaceVariant,
                        ),
                      ),
                    if (product.availability != StockStatus.available)
                      StockStatusLabel(status: product.availability),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

/// A promotion badge on a card: one line of `labelSmall` on
/// `primaryContainer`, radius `sm`, ellipsised when too long.
class PromotionBadgeLabel extends StatelessWidget {
  const PromotionBadgeLabel({required this.text, super.key});

  final String text;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final colors = theme.colorScheme;
    return DecoratedBox(
      key: const Key('product-card-badge'),
      decoration: BoxDecoration(
        color: colors.primaryContainer,
        borderRadius: BorderRadius.circular(AppRadius.sm),
      ),
      child: Padding(
        padding: const EdgeInsetsDirectional.symmetric(
          horizontal: AppSpacing.space2,
          vertical: AppSpacing.space1,
        ),
        child: Text(
          text,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: theme.textTheme.labelSmall?.copyWith(
            color: colors.onPrimaryContainer,
          ),
        ),
      ),
    );
  }
}
