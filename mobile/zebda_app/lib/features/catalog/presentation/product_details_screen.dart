import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/back_to_home.dart';
import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/network/api_failure.dart';
import '../../../core/ui/feedback.dart';
import '../../../core/ui/price_text.dart';
import '../../../core/ui/skeleton.dart';
import '../../../core/ui/zebda_network_image.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../../cart/presentation/widgets/add_to_cart_control.dart';
import '../domain/catalog.dart';
import 'product_details_controller.dart';
import 'widgets/stock_status_label.dart';

/// M08 product details (P3 scope, 07): image carousel with page indicator,
/// name, variant chips (when > 1), price of the selected variant, its stock
/// status, the cart control for it (add button or stepper), promotion
/// badges and description.
///
/// With [addToCartVariantId] (`?addToCart=`, the return location after a
/// guest logged in from "add to cart"), that variant is preselected and, for
/// a customer, added once (D-048 pending add-to-cart).
class ProductDetailsScreen extends ConsumerStatefulWidget {
  const ProductDetailsScreen({
    required this.productId,
    this.addToCartVariantId,
    super.key,
  });

  final String productId;

  /// Variant to preselect and add after login; unknown IDs are ignored.
  final String? addToCartVariantId;

  @override
  ConsumerState<ProductDetailsScreen> createState() =>
      _ProductDetailsScreenState();
}

class _ProductDetailsScreenState extends ConsumerState<ProductDetailsScreen> {
  /// Selected variant (UI state only).
  int _selected = 0;

  /// The `addToCart` value already applied by this screen instance
  /// (preselection and pending add happen once; rebuilds never re-add).
  String? _appliedAddToCart;

  static bool _isNotFound(Object? error) =>
      error is ApiProblem && error.status == 404;

  /// Applies `?addToCart=` on the first data: selects the variant when it
  /// belongs to [product], then runs the pending add after this frame.
  void _applyAddToCart(ProductDetails product) {
    final variantId = widget.addToCartVariantId;
    if (variantId == null || variantId == _appliedAddToCart) {
      return;
    }
    _appliedAddToCart = variantId;
    final index = product.variants.indexWhere((v) => v.id == variantId);
    if (index < 0) {
      return;
    }
    _selected = index;
    final outOfStock =
        product.variants[index].availability == StockStatus.outOfStock;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) {
        runPendingAddToCart(
          context,
          ref,
          variantId: variantId,
          outOfStock: outOfStock,
        );
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final provider = productDetailsControllerProvider(widget.productId);
    final details = ref.watch(provider);
    final value = details.value;

    final Widget body;
    if (details.hasError && !details.isLoading) {
      body = _isNotFound(details.error)
          ? const _Unavailable()
          : ErrorRetryView(
              error: details.error,
              onRetry: () => ref.read(provider.notifier).retry(),
            );
    } else if (value == null) {
      body = const _DetailsSkeleton();
    } else {
      _applyAddToCart(value);
      body = _content(context, l10n, value);
    }

    return BackToHomeScope(
      child: Scaffold(
        appBar: AppBar(
          leading: const BackToHomeButton(),
          title: value == null
              ? null
              : Text(value.name, maxLines: 1, overflow: TextOverflow.ellipsis),
        ),
        body: SafeArea(child: body),
      ),
    );
  }

  Widget _content(
    BuildContext context,
    AppLocalizations l10n,
    ProductDetails product,
  ) {
    final theme = Theme.of(context);
    final variants = product.variants;
    final variant = variants.isEmpty
        ? null
        : variants[_selected.clamp(0, variants.length - 1)];
    final description = product.description;

    return ListView(
      key: const Key('details-list'),
      children: [
        _ImageCarousel(
          key: ValueKey(product.id),
          images: product.images,
          productName: product.name,
        ),
        Padding(
          padding: const EdgeInsets.all(AppSpacing.space4),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            spacing: AppSpacing.space4,
            children: [
              Text(
                product.name,
                key: const Key('details-name'),
                style: theme.textTheme.headlineSmall,
              ),
              if (variants.length > 1)
                Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  spacing: AppSpacing.space2,
                  children: [
                    Text(l10n.variantsLabel, style: theme.textTheme.titleSmall),
                    Wrap(
                      key: const Key('details-variants'),
                      spacing: AppSpacing.space2,
                      runSpacing: AppSpacing.space2,
                      children: [
                        for (var i = 0; i < variants.length; i++)
                          ChoiceChip(
                            key: Key('variant-${variants[i].id}'),
                            label: Text(variants[i].name),
                            selected: i == _selected,
                            onSelected: (_) => setState(() => _selected = i),
                          ),
                      ],
                    ),
                  ],
                ),
              if (variant != null) ...[
                if (variants.length == 1)
                  Text(
                    variant.name,
                    key: const Key('details-single-variant'),
                    style: theme.textTheme.titleSmall,
                  ),
                PriceText(
                  key: const Key('details-price'),
                  price: variant.price,
                  salePrice: variant.salePrice,
                  large: true,
                ),
                StockStatusLabel(status: variant.availability, large: true),
                AddToCartControl(
                  key: ValueKey('cart-control-${variant.id}'),
                  productId: product.id,
                  variantId: variant.id,
                  outOfStock: variant.availability == StockStatus.outOfStock,
                ),
              ],
              if (product.promotionBadges.isNotEmpty)
                Wrap(
                  key: const Key('details-badges'),
                  spacing: AppSpacing.space2,
                  runSpacing: AppSpacing.space2,
                  children: [
                    for (final badge in product.promotionBadges)
                      Chip(label: Text(badge)),
                  ],
                ),
              if (description != null && description.trim().isNotEmpty) ...[
                Semantics(
                  header: true,
                  container: true,
                  child: Text(
                    l10n.descriptionTitle,
                    style: theme.textTheme.titleMedium,
                  ),
                ),
                Text(
                  description,
                  key: const Key('details-description'),
                  style: theme.textTheme.bodyMedium,
                ),
              ],
            ],
          ),
        ),
      ],
    );
  }
}

/// Full-width square carousel of the `large` renditions (radius `none`)
/// with a page indicator; a placeholder when there is no image.
class _ImageCarousel extends StatefulWidget {
  const _ImageCarousel({
    required this.images,
    required this.productName,
    super.key,
  });

  final List<ProductImage> images;
  final String productName;

  @override
  State<_ImageCarousel> createState() => _ImageCarouselState();
}

class _ImageCarouselState extends State<_ImageCarousel>
    with SingleTickerProviderStateMixin {
  late final TabController _indicator = TabController(
    length: widget.images.isEmpty ? 1 : widget.images.length,
    vsync: this,
  );

  @override
  void dispose() {
    _indicator.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final images = widget.images;
    if (images.isEmpty) {
      return const AspectRatio(
        key: Key('details-no-image'),
        aspectRatio: 1,
        child: ImagePlaceholder(),
      );
    }
    return Column(
      children: [
        AspectRatio(
          aspectRatio: 1,
          child: PageView.builder(
            key: const Key('details-carousel'),
            itemCount: images.length,
            onPageChanged: (page) => setState(() => _indicator.index = page),
            itemBuilder: (context, index) => ZebdaNetworkImage(
              key: Key('details-image-${images[index].id}'),
              url: images[index].largeUrl,
              semanticLabel: widget.productName,
            ),
          ),
        ),
        if (images.length > 1)
          Padding(
            padding: const EdgeInsets.only(top: AppSpacing.space2),
            child: Semantics(
              label: l10n.productImageOf(_indicator.index + 1, images.length),
              excludeSemantics: true,
              child: TabPageSelector(
                key: const Key('details-indicator'),
                controller: _indicator,
              ),
            ),
          ),
      ],
    );
  }
}

class _Unavailable extends StatelessWidget {
  const _Unavailable();

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.space6),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              l10n.productUnavailable,
              key: const Key('details-unavailable'),
              style: Theme.of(context).textTheme.titleMedium,
              textAlign: TextAlign.center,
            ),
            const SizedBox(height: AppSpacing.space4),
            FilledButton(
              key: const Key('details-unavailable-back'),
              style: FilledButton.styleFrom(
                minimumSize: const Size(
                  AppSizes.buttonMinWidth,
                  AppSizes.minTouchTarget,
                ),
              ),
              onPressed: () => context.go(AppRoutes.home),
              child: Text(l10n.backHome),
            ),
          ],
        ),
      ),
    );
  }
}

class _DetailsSkeleton extends StatelessWidget {
  const _DetailsSkeleton();

  @override
  Widget build(BuildContext context) => SkeletonScope(
    key: const Key('details-loading'),
    child: ListView(
      physics: const NeverScrollableScrollPhysics(),
      children: const [
        AspectRatio(aspectRatio: 1, child: SkeletonBox(radius: AppRadius.none)),
        Padding(
          padding: EdgeInsets.all(AppSpacing.space4),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            spacing: AppSpacing.space3,
            children: [
              SkeletonBox(
                width: AppSizes.productCardWidth,
                height: AppSpacing.space6,
              ),
              SkeletonBox(
                width: AppSizes.buttonMinWidth,
                height: AppSpacing.space6,
              ),
            ],
          ),
        ),
      ],
    ),
  );
}
