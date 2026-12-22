import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/app/auth_redirect.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';

const _unknown = AuthUnknown();
const _guest = Unauthenticated();
const _sessionEnded = Unauthenticated(signedOut: true);
const _incomplete = Authenticated(
  customerId: 'c',
  profileComplete: false,
  passwordSet: true,
);
const _complete = Authenticated(
  customerId: 'c',
  profileComplete: true,
  passwordSet: true,
  fullName: 'x',
);

/// Signed in without a password (new customer, profile incomplete).
const _noPasswordNew = Authenticated(
  customerId: 'c',
  profileComplete: false,
  passwordSet: false,
);

/// Existing customer, profile complete, no password yet.
const _noPassword = Authenticated(
  customerId: 'c',
  profileComplete: true,
  passwordSet: false,
  fullName: 'x',
);

/// Forgot password: signed in by OTP, new password not saved yet.
const _reset = Authenticated(
  customerId: 'c',
  profileComplete: true,
  passwordSet: true,
  passwordResetPending: true,
  fullName: 'x',
);

String _enc(String from) => Uri.encodeQueryComponent(from);

String _createPassword(String? from) =>
    from == null ? '/create-password' : '/create-password?from=${_enc(from)}';

String _login(String from) => '/login?from=${_enc(from)}';

/// Guest-open locations (P3.7 route classes): stay for both guest states.
const _guestOpen = [
  '/home',
  '/categories',
  '/categories/x',
  '/search',
  '/products',
  '/products?onSale=true',
  '/products/x',
  '/products/x?addToCart=v',
  '/account',
  '/server-status',
  '/g/ABC',
];

/// Customer-only locations (deny by default).
const _customerOnly = [
  '/cart',
  '/account/addresses',
  '/account/addresses/new',
  '/account/addresses/a-1',
  '/account/addresses?x=1',
  '/nope',
  '/products/x/y',
  '/categories/x/y',
  '/g',
  '/g/ABC/x',
];

/// AC 3 (P3.7 table): both guest columns, every row.
List<(String, AuthState, String, String?)> _guestCases() {
  final cases = <(String, AuthState, String, String?)>[];
  for (final (label, state) in [
    ('guest', _guest),
    ('session ended', _sessionEnded),
  ]) {
    final signedOut = state.signedOut;
    cases.addAll([
      // Splash: guest-open from -> there; customer-only from -> login.
      ('$label on splash without from', state, '/', '/home'),
      (
        '$label on splash with a guest-open from',
        state,
        '/?from=${_enc('/products/x?addToCart=v')}',
        '/products/x?addToCart=v',
      ),
      (
        '$label on splash with a join from',
        state,
        '/?from=${_enc('/g/ABC')}',
        '/g/ABC',
      ),
      (
        '$label on splash with /account from',
        state,
        '/?from=${_enc('/account')}',
        '/account',
      ),
      (
        '$label on splash with a customer-only from',
        state,
        '/?from=${_enc('/account/addresses')}',
        _login('/account/addresses'),
      ),
      (
        '$label on splash with /cart from',
        state,
        '/?from=${_enc('/cart')}',
        _login('/cart'),
      ),
      (
        '$label on splash with an unknown-path from',
        state,
        '/?from=${_enc('/nope')}',
        _login('/nope'),
      ),
      (
        '$label on splash with an unsafe from',
        state,
        '/?from=${_enc('//evil.com')}',
        '/home',
      ),
      (
        '$label on splash with an entry-path from',
        state,
        '/?from=${_enc('/login')}',
        '/home',
      ),
      // Login stays.
      ('$label on login', state, '/login', null),
      ('$label on login with from', state, _login('/cart'), null),
      ('$label on otp', state, '/login/otp', null),
      ('$label on otp with from', state, '/login/otp?from=%2Fcart', null),
      ('$label on password login', state, '/login/password', null),
      (
        '$label on password login with from',
        state,
        '/login/password?from=%2Fcart',
        null,
      ),
      // Create-password -> home (no session).
      ('$label on create-password', state, '/create-password', '/home'),
      (
        '$label on create-password with from',
        state,
        '/create-password?from=%2Fcart',
        '/home',
      ),
      (
        '$label on splash with a create-password from',
        state,
        '/?from=${_enc('/create-password')}',
        '/home',
      ),
      // Complete-profile -> home.
      ('$label on complete-profile', state, '/complete-profile', '/home'),
      (
        '$label on complete-profile with from',
        state,
        '/complete-profile?from=%2Fcart',
        '/home',
      ),
      // Guest-open stays.
      for (final location in _guestOpen)
        ('$label on guest-open $location', state, location, null),
      // Customer-only -> login with from, or home after a session ended.
      for (final location in _customerOnly)
        (
          '$label on customer-only $location',
          state,
          location,
          signedOut ? '/home' : _login(location),
        ),
    ]);
  }
  return cases;
}

/// AC 3: (state, location) -> expected redirect (`null` = stay).
final _cases = <(String, AuthState, String, String?)>[
  // AuthUnknown -> splash, remembering the destination.
  ('unknown on splash stays', _unknown, '/', null),
  ('unknown on home', _unknown, '/home', '/?from=${_enc('/home')}'),
  ('unknown on join', _unknown, '/g/ABC', '/?from=${_enc('/g/ABC')}'),
  ('unknown on login', _unknown, '/login', '/'),
  (
    'unknown on login keeps its from',
    _unknown,
    '/login?from=%2Faccount',
    '/?from=${_enc('/account')}',
  ),
  (
    'unknown on a product keeps addToCart',
    _unknown,
    '/products/x?addToCart=v',
    '/?from=${_enc('/products/x?addToCart=v')}',
  ),
  ('unknown on cart', _unknown, '/cart', '/?from=${_enc('/cart')}'),
  ..._guestCases(),
  // Authenticated, profile incomplete.
  ('incomplete on complete-profile', _incomplete, '/complete-profile', null),
  ('incomplete on join stays', _incomplete, '/g/ABC', null),
  ('incomplete on splash', _incomplete, '/', '/complete-profile'),
  ('incomplete on otp', _incomplete, '/login/otp', '/complete-profile'),
  (
    'incomplete on otp with from',
    _incomplete,
    '/login/otp?from=%2Faccount',
    '/complete-profile?from=${_enc('/account')}',
  ),
  (
    'incomplete on otp with a join from',
    _incomplete,
    '/login/otp?from=%2Fg%2FABC',
    '/g/ABC',
  ),
  (
    'incomplete on otp with a pending add-to-cart from',
    _incomplete,
    '/login/otp?from=${_enc('/products/p?addToCart=v')}',
    '/complete-profile?from=${_enc('/products/p?addToCart=v')}',
  ),
  (
    'incomplete on home',
    _incomplete,
    '/home',
    '/complete-profile?from=${_enc('/home')}',
  ),
  (
    'incomplete on account',
    _incomplete,
    '/account',
    '/complete-profile?from=${_enc('/account')}',
  ),
  (
    'incomplete on a product',
    _incomplete,
    '/products/x',
    '/complete-profile?from=${_enc('/products/x')}',
  ),
  (
    'incomplete on cart',
    _incomplete,
    '/cart',
    '/complete-profile?from=${_enc('/cart')}',
  ),
  (
    'incomplete on addresses',
    _incomplete,
    '/account/addresses',
    '/complete-profile?from=${_enc('/account/addresses')}',
  ),
  // Authenticated, profile complete.
  ('complete on splash', _complete, '/', '/home'),
  ('complete on login', _complete, '/login', '/home'),
  ('complete on otp', _complete, '/login/otp', '/home'),
  ('complete on complete-profile', _complete, '/complete-profile', '/home'),
  ('complete on home stays', _complete, '/home', null),
  ('complete on account stays', _complete, '/account/addresses/new', null),
  ('complete on cart stays', _complete, '/cart', null),
  ('complete on join stays', _complete, '/g/ABC', null),
  ('complete on server status stays', _complete, '/server-status', null),
  // from round-trip.
  (
    'from round-trip via otp',
    _complete,
    '/login/otp?from=%2Faccount%2Faddresses',
    '/account/addresses',
  ),
  (
    'from round-trip via otp keeps addToCart',
    _complete,
    '/login/otp?from=${_enc('/products/p?addToCart=v')}',
    '/products/p?addToCart=v',
  ),
  (
    'from round-trip via complete-profile',
    _complete,
    '/complete-profile?from=%2Fg%2FABC',
    '/g/ABC',
  ),
  (
    'from with query survives',
    _complete,
    '/?from=${_enc('/account?tab=1')}',
    '/account?tab=1',
  ),
  // Unsafe from values are rejected.
  (
    'rejects protocol-relative //evil.com',
    _complete,
    '/login?from=${_enc('//evil.com')}',
    '/home',
  ),
  (
    'rejects absolute https URL',
    _complete,
    '/login?from=${_enc('https://evil.com/x')}',
    '/home',
  ),
  (
    'rejects backslash trick',
    _complete,
    '/login?from=${_enc(r'/\evil.com')}',
    '/home',
  ),
  ('rejects relative path', _complete, '/login?from=account', '/home'),
  (
    'rejects an entry path as from (no loop)',
    _complete,
    '/login?from=%2Flogin',
    '/home',
  ),
  (
    'rejects create-password as from (no loop)',
    _complete,
    '/login?from=%2Fcreate-password',
    '/home',
  ),
  ..._needsPasswordCases(),
];

/// P1.9 AC 27: a customer who needs a password is kept on M03a whatever is
/// requested; `from` travels on through M03a to M04 or the destination.
List<(String, AuthState, String, String?)> _needsPasswordCases() {
  const everyClass = [
    ..._guestOpen,
    ..._customerOnly,
    '/complete-profile',
    '/login',
  ];
  final cases = <(String, AuthState, String, String?)>[];
  for (final (label, state) in [
    ('no password (new)', _noPasswordNew),
    ('no password', _noPassword),
    ('reset pending', _reset),
  ]) {
    cases.addAll([
      ('$label on create-password stays', state, '/create-password', null),
      (
        '$label on create-password with from stays',
        state,
        '/create-password?from=%2Fcart',
        null,
      ),
      ('$label on splash', state, '/', _createPassword(null)),
      (
        '$label on splash with from',
        state,
        '/?from=${_enc('/cart')}',
        _createPassword('/cart'),
      ),
      ('$label on otp', state, '/login/otp', _createPassword(null)),
      (
        '$label on otp with from',
        state,
        '/login/otp?from=${_enc('/products/p?addToCart=v')}',
        _createPassword('/products/p?addToCart=v'),
      ),
      (
        '$label on otp with a join from',
        state,
        '/login/otp?from=%2Fg%2FABC',
        _createPassword('/g/ABC'),
      ),
      (
        '$label on login with from',
        state,
        _login('/cart'),
        _createPassword('/cart'),
      ),
      (
        '$label on password login with from',
        state,
        '/login/password?from=%2Fcart',
        _createPassword('/cart'),
      ),
      (
        '$label on complete-profile with from',
        state,
        '/complete-profile?from=%2Fcart',
        _createPassword('/cart'),
      ),
      for (final location in everyClass)
        (
          '$label on $location',
          state,
          location,
          location == '/complete-profile' || location == '/login'
              ? _createPassword(null)
              : _createPassword(location),
        ),
    ]);
  }
  cases.addAll([
    // from carried through create-password -> M04 -> destination.
    (
      'password saved, incomplete: create-password -> M04 with from',
      _incomplete,
      _createPassword('/products/p?addToCart=v'),
      '/complete-profile?from=${_enc('/products/p?addToCart=v')}',
    ),
    (
      'password saved, incomplete: create-password without from -> M04',
      _incomplete,
      '/create-password',
      '/complete-profile',
    ),
    (
      'password saved, incomplete: create-password with a join from -> join',
      _incomplete,
      _createPassword('/g/ABC'),
      '/g/ABC',
    ),
    (
      'password saved, complete: create-password -> from',
      _complete,
      _createPassword('/cart'),
      '/cart',
    ),
    (
      'password saved, complete: create-password without from -> home',
      _complete,
      '/create-password',
      '/home',
    ),
    (
      'password saved, complete: create-password with a join from -> join',
      _complete,
      _createPassword('/g/ABC'),
      '/g/ABC',
    ),
    (
      'unknown on create-password keeps its from',
      _unknown,
      _createPassword('/cart'),
      '/?from=${_enc('/cart')}',
    ),
  ]);
  return cases;
}

void main() {
  for (final (name, state, location, expected) in _cases) {
    test(name, () {
      expect(authRedirect(state, Uri.parse(location)), expected);
    });
  }

  group('splash held until the brand animation built the mark (D-056)', () {
    for (final (name, state, location, expected) in _cases) {
      final uri = Uri.parse(location);
      test(name, () {
        expect(
          authRedirect(state, uri, introDone: false),
          uri.path == '/' ? isNull : expected,
        );
      });
    }
  });

  test('safeFrom accepts only local paths', () {
    expect(safeFrom(Uri.parse('/x?from=%2Fhome')), '/home');
    expect(safeFrom(Uri.parse('/x')), isNull);
    expect(safeFrom(Uri.parse('/x?from=${_enc('//a.b')}')), isNull);
    expect(safeFrom(Uri.parse('/x?from=${_enc('http://a.b')}')), isNull);
  });

  group('F6: session end, then acknowledged (P4 C1)', () {
    const blocked = Unauthenticated(signedOut: true, notice: 'حسابك موقوف');

    for (final state in const [_sessionEnded, blocked]) {
      test('right after the end (notice: ${state.notice != null}): '
          'customer-only -> /home, guest-open stays', () {
        expect(authRedirect(state, Uri.parse('/cart')), '/home');
        expect(authRedirect(state, Uri.parse('/orders/x')), '/home');
        expect(authRedirect(state, Uri.parse('/home')), isNull);
        expect(authRedirect(state, Uri.parse('/account')), isNull);
      });
    }

    test('after the acknowledgement (cold-start guest rules): customer-only '
        '-> /login?from=', () {
      expect(
        authRedirect(_guest, Uri.parse('/cart')),
        '/login?from=${_enc('/cart')}',
      );
      expect(
        authRedirect(_guest, Uri.parse('/orders/x')),
        '/login?from=${_enc('/orders/x')}',
      );
    });

    test('isGuestOpenPath is the guest allow-list used for the '
        'acknowledgement', () {
      for (final path in [
        '/home',
        '/categories',
        '/categories/c-1',
        '/search',
        '/products',
        '/products/p-1',
        '/account',
        '/server-status',
        '/g/abc',
      ]) {
        expect(isGuestOpenPath(path), isTrue, reason: path);
      }
      for (final path in [
        '/cart',
        '/account/addresses',
        '/orders',
        '/notifications',
        '/login',
        '/',
        '/products/p-1/x',
      ]) {
        expect(isGuestOpenPath(path), isFalse, reason: path);
      }
    });
  });
}
