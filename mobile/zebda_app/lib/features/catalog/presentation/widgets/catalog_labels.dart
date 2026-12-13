import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/zebda_colors.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../domain/catalog.dart';

/// Arabic labels for the catalog enums (presentation only).
extension StockStatusLabels on StockStatus {
  String label(AppLocalizations l10n) => switch (this) {
    StockStatus.available => l10n.stockAvailable,
    StockStatus.lowStock => l10n.stockLow,
    StockStatus.outOfStock => l10n.stockOut,
  };

  IconData get icon => switch (this) {
    StockStatus.available => Icons.check_circle_outline,
    StockStatus.lowStock => Icons.error_outline,
    StockStatus.outOfStock => Icons.remove_circle_outline,
  };

  /// Status colour role (never the only signal: icon + text, docs/13 §9).
  Color color(BuildContext context) => switch (this) {
    StockStatus.available => ZebdaColors.of(context).success,
    StockStatus.lowStock => ZebdaColors.of(context).warning,
    StockStatus.outOfStock => Theme.of(context).colorScheme.error,
  };
}

extension ProductSortLabels on ProductSort {
  /// Label in the sort menu (M06). `relevance` is only used by search.
  String label(AppLocalizations l10n) => switch (this) {
    ProductSort.relevance => l10n.sortRelevance,
    ProductSort.newest => l10n.sortNewest,
    ProductSort.priceAsc => l10n.sortPriceAsc,
    ProductSort.priceDesc => l10n.sortPriceDesc,
  };
}
