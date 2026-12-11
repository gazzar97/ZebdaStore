import 'package:fake_async/fake_async.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/time/ticker.dart';

void main() {
  test('PeriodicTicker emits once per second', () {
    fakeAsync((async) {
      var ticks = 0;
      final sub = const PeriodicTicker().seconds().listen((_) => ticks++);

      async.elapse(const Duration(milliseconds: 3500));
      expect(ticks, 3);

      sub.cancel();
      async.elapse(const Duration(seconds: 2));
      expect(ticks, 3, reason: 'stops after cancel');
    });
  });
}
