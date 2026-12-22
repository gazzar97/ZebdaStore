import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/api/api_client_provider.dart';
import '../data/api_orders_repository.dart';
import '../domain/orders.dart';

part 'orders_providers.g.dart';

@Riverpod(keepAlive: true)
OrdersRepository ordersRepository(Ref ref) =>
    ApiOrdersRepository(ref.watch(apiClientProvider));
