import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/app/auth_redirect.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';

const _unknown = AuthUnknown();
const _signedOutByServer = Unauthenticated();
const _loggedOut = Unauthenticated(signedOut: true);
const _incomplete = Authenticated(customerId: 'c', profileComplete: false);
const _complete = Authenticated(
  customerId: 'c',
  profileComplete: true,
  fullName: 'x',
);

String _enc(String from) => Uri.encodeQueryComponent(from);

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
  // Unauthenticated: public routes stay, everything else -> /login?from=.
  ('unauth on login', _signedOutByServer, '/login', null),
  ('unauth on otp', _signedOutByServer, '/login/otp', null),
  ('unauth on join', _signedOutByServer, '/g/ABC', null),
  ('unauth on server status', _signedOutByServer, '/server-status', null),
  ('unauth on splash', _signedOutByServer, '/', '/login'),
  (
    'unauth on splash with from',
    _signedOutByServer,
    '/?from=%2Faccount',
    '/login?from=${_enc('/account')}',
  ),
  (
    'unauth on splash with a public from goes there',
    _signedOutByServer,
    '/?from=%2Fg%2FABC',
    '/g/ABC',
  ),
  (
    'unauth on home',
    _signedOutByServer,
    '/home',
    '/login?from=${_enc('/home')}',
  ),
  (
    'unauth on account keeps query',
    _signedOutByServer,
    '/account/addresses?x=1',
    '/login?from=${_enc('/account/addresses?x=1')}',
  ),
  (
    'unauth on complete-profile',
    _signedOutByServer,
    '/complete-profile',
    '/login',
  ),
  ('explicit logout drops the destination', _loggedOut, '/account', '/login'),
  ('explicit logout on login stays', _loggedOut, '/login', null),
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
  // Authenticated, profile complete.
  ('complete on splash', _complete, '/', '/home'),
  ('complete on login', _complete, '/login', '/home'),
  ('complete on otp', _complete, '/login/otp', '/home'),
  ('complete on complete-profile', _complete, '/complete-profile', '/home'),
  ('complete on home stays', _complete, '/home', null),
  ('complete on account stays', _complete, '/account/addresses/new', null),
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
    'unauth: unsafe from on splash is dropped',
    _signedOutByServer,
    '/?from=${_enc('//evil.com')}',
    '/login',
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
