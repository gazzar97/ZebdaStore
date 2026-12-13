import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/back_to_home.dart';
import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/catalog.dart';
import 'catalog_providers.dart';
import 'widgets/catalog_labels.dart';
import 'widgets/product_results.dart';

/// M06 product listing.
///
/// - `/categories/:categoryId` ([categoryId] set): title = category name,
///   chips "all" + direct children (from the cached category list);
///   a chip re-queries with that child id.
/// - `/products?onSale=&sort=`: title on sale / newest / products.
///
/// Both have the sort menu (newest, price ascending, price descending).
class ProductListingScreen extends ConsumerStatefulWidget {
  const ProductListingScreen({
    this.categoryId,
    this.onSale = false,
    this.sort,
    super.key,
  });

  final String? categoryId;
  final bool onSale;

  /// Initial sort (`null` = API default, i.e. newest).
  final ProductSort? sort;

  @override
  ConsumerState<ProductListingScreen> createState() =>
      _ProductListingScreenState();
}

class _ProductListingScreenState extends ConsumerState<ProductListingScreen> {
  static const _sortOptions = [
    ProductSort.newest,
    ProductSort.priceAsc,
    ProductSort.priceDesc,
  ];

  /// Selected sub-category chip (`null` = "all").
  String? _childId;
  late ProductSort? _sort = widget.sort;

  ProductQuery get _query => ProductQuery(
    categoryId: _childId ?? widget.categoryId,
    onSale: widget.onSale ? true : null,
    sort: _sort,
  );

  String _title(AppLocalizations l10n, List<Category>? categories) {
    final id = widget.categoryId;
    if (id != null) {
      for (final c in categories ?? const <Category>[]) {
        if (c.id == id) {
          return c.name;
        }
      }
      return l10n.productsTitle;
    }
    if (widget.onSale) {
      return l10n.homeOnSale;
    }
    if (widget.sort == ProductSort.newest) {
      return l10n.homeNewest;
    }
    return l10n.productsTitle;
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final categoryId = widget.categoryId;
    final categories = categoryId == null
        ? null
        : ref.watch(categoriesProvider).value;
    final children = categoryId == null
        ? const <Category>[]
        : [
            for (final c in categories ?? const <Category>[])
              if (c.parentId == categoryId) c,
          ];

    return BackToHomeScope(
      child: Scaffold(
        appBar: AppBar(
          leading: const BackToHomeButton(),
          title: Text(
            _title(l10n, categories),
            key: const Key('listing-title'),
          ),
          actions: [
            PopupMenuButton<ProductSort>(
              key: const Key('listing-sort'),
              icon: const Icon(Icons.sort),
              tooltip: l10n.sortTooltip,
              initialValue: _sort ?? ProductSort.newest,
              onSelected: (sort) => setState(() => _sort = sort),
              itemBuilder: (context) => [
                for (final sort in _sortOptions)
                  CheckedPopupMenuItem(
                    key: Key('listing-sort-${sort.name}'),
                    value: sort,
                    checked: (_sort ?? ProductSort.newest) == sort,
                    child: Text(sort.label(l10n)),
                  ),
              ],
            ),
          ],
        ),
        body: SafeArea(
          child: ProductResults(
            query: _query,
            empty: l10n.listingEmpty,
            onOpen: (product) =>
                context.push(AppRoutes.productPath(product.id)),
            header: [
              if (children.isNotEmpty)
                SliverToBoxAdapter(
                  child: _SubcategoryChips(
                    children: children,
                    selected: _childId,
                    onSelected: (id) => setState(() => _childId = id),
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }
}

class _SubcategoryChips extends StatelessWidget {
  const _SubcategoryChips({
    required this.children,
    required this.selected,
    required this.onSelected,
  });

  final List<Category> children;
  final String? selected;
  final ValueChanged<String?> onSelected;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return SingleChildScrollView(
      key: const Key('listing-chips'),
      scrollDirection: Axis.horizontal,
      padding: const EdgeInsetsDirectional.fromSTEB(
        AppSpacing.space4,
        AppSpacing.space2,
        AppSpacing.space4,
        0,
      ),
      child: Row(
        spacing: AppSpacing.space2,
        children: [
          ChoiceChip(
            key: const Key('chip-all'),
            label: Text(l10n.allChip),
            selected: selected == null,
            onSelected: (_) => onSelected(null),
          ),
          for (final child in children)
            ChoiceChip(
              key: Key('chip-${child.id}'),
              label: Text(child.name),
              selected: selected == child.id,
              onSelected: (_) => onSelected(child.id),
            ),
        ],
      ),
    );
  }
}
