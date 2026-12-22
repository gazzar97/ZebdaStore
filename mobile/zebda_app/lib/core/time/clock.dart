import 'package:riverpod_annotation/riverpod_annotation.dart';

part 'clock.g.dart';

/// The current instant in UTC (e.g. relative times on M21). Injectable so
/// tests and goldens use a fixed time.
@Riverpod(keepAlive: true)
DateTime Function() clock(Ref ref) => _utcNow;

DateTime _utcNow() => DateTime.now().toUtc();
