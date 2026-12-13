import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/app/auth_redirect.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';

const _unknown = AuthUnknown();
const _guest = Unauthenticated();
const _sessionEnded = Unauthenticated(signedOut: true);
const _incomplete = Authenticated(customerId: 'c', profileComplete: false);
const _complete = Authenticated(
  customerId: 'c',
  profileComplete: true,
  fullName: 'x',
);

String _enc(String from) => Uri.encodeQueryComponent(from);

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
];

void main() {
  for (final (name, state, location, expected) in _cases) {
    test(name, () {
      expect(authRedirect(state, Uri.parse(location)), expected);
    });
  }

  test('safeFrom accepts only local paths', () {
    expect(safeFrom(Uri.parse('/x?from=%2Fhome')), '/home');
    expect(safeFrom(Uri.parse('/x')), isNull);
    expect(safeFrom(Uri.parse('/x?from=${_enc('//a.b')}')), isNull);
    expect(safeFrom(Uri.parse('/x?from=${_enc('http://a.b')}')), isNull);
  });
}
