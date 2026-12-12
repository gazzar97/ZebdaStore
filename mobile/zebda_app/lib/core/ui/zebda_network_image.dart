import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../app/theme/app_tokens.dart';
import '../../l10n/gen/app_localizations.dart';
import '../config/app_config.dart';

part 'zebda_network_image.g.dart';

/// Creates the [ImageProvider] for an absolute image URL.
typedef NetworkImageProviderFactory = ImageProvider Function(Uri url);

/// Disk-cached network images (`cached_network_image`, 04 §5). Tests
/// override it with an in-memory image (no network in tests).
@Riverpod(keepAlive: true)
NetworkImageProviderFactory networkImageProviderFactory(Ref ref) =>
    (url) => CachedNetworkImageProvider(url.toString());

/// A catalog image: [url] is relative to the API origin
/// (`/api/v1/images/{id}/{size}`, 06 §1) and resolved against
/// `AppConfig.apiBaseUrl`. Fills its box with [fit]; shows a
/// `surfaceContainerHighest` box while loading and an icon placeholder
/// (with an Arabic semantic label) when there is no image or it fails.
class ZebdaNetworkImage extends ConsumerWidget {
  const ZebdaNetworkImage({
    required this.url,
    this.fit = BoxFit.cover,
    this.semanticLabel,
    super.key,
  });

  final String? url;
  final BoxFit fit;

  /// Describes the image; `null` excludes it from semantics (decorative,
  /// e.g. a card whose label already names the product).
  final String? semanticLabel;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final relative = url;
    if (relative == null || relative.isEmpty) {
      return const ImagePlaceholder();
    }
    final absolute = ref.watch(appConfigProvider).apiBaseUrl.resolve(relative);
    final provider = ref.watch(networkImageProviderFactoryProvider)(absolute);
    return Image(
      image: provider,
      fit: fit,
      width: double.infinity,
      height: double.infinity,
      semanticLabel: semanticLabel,
      excludeFromSemantics: semanticLabel == null,
      frameBuilder: (context, child, frame, wasSynchronouslyLoaded) =>
          wasSynchronouslyLoaded || frame != null ? child : const _LoadingBox(),
      errorBuilder: (context, error, stackTrace) => const ImagePlaceholder(),
    );
  }
}

/// No image (or a failed one): a neutral box with an icon.
class ImagePlaceholder extends StatelessWidget {
  const ImagePlaceholder({super.key});

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    return ColoredBox(
      key: const Key('image-placeholder'),
      color: colors.surfaceContainerHighest,
      child: Center(
        child: Icon(
          Icons.image_not_supported_outlined,
          size: AppSizes.icon,
          color: colors.onSurfaceVariant,
          semanticLabel: AppLocalizations.of(context).noImage,
        ),
      ),
    );
  }
}

class _LoadingBox extends StatelessWidget {
  const _LoadingBox();

  @override
  Widget build(BuildContext context) => SizedBox.expand(
    child: ColoredBox(
      color: Theme.of(context).colorScheme.surfaceContainerHighest,
    ),
  );
}
