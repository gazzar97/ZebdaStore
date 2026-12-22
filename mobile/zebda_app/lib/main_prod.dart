import 'bootstrap.dart';
import 'core/config/app_config.dart';

/// Prod flavor entrypoint.
Future<void> main() => bootstrap(Flavor.prod);
