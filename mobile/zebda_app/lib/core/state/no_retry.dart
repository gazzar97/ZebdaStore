/// Riverpod `retry` policy: no automatic retry. Screens offer an explicit
/// retry button instead.
Duration? noRetry(int retryCount, Object error) => null;
