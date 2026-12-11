import 'package:riverpod_annotation/riverpod_annotation.dart';

part 'ticker.g.dart';

/// Emits once per second; drives UI countdowns (e.g. OTP resend).
///
/// Injectable so widget tests can advance countdowns deterministically.
abstract interface class Ticker {
  Stream<void> seconds();
}

final class PeriodicTicker implements Ticker {
  const PeriodicTicker();

  @override
  Stream<void> seconds() => Stream<void>.periodic(const Duration(seconds: 1));
}

@Riverpod(keepAlive: true)
Ticker ticker(Ref ref) => const PeriodicTicker();
