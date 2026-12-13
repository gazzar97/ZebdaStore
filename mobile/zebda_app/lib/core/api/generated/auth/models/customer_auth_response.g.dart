// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'customer_auth_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CustomerAuthResponse _$CustomerAuthResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'accessToken',
      'accessTokenExpiresAt',
      'refreshToken',
      'refreshTokenExpiresAt',
      'customer',
    ],
    disallowNullValues: const [
      'accessToken',
      'accessTokenExpiresAt',
      'refreshToken',
      'refreshTokenExpiresAt',
      'customer',
    ],
  );
  return CustomerAuthResponse(
    accessToken: json['accessToken'] as String,
    accessTokenExpiresAt: CustomerAuthResponse._read_accessTokenExpiresAt(
      json['accessTokenExpiresAt'],
    ),
    refreshToken: json['refreshToken'] as String,
    refreshTokenExpiresAt: CustomerAuthResponse._read_refreshTokenExpiresAt(
      json['refreshTokenExpiresAt'],
    ),
    customer: AuthCustomer.fromJson(json['customer'] as Map<String, dynamic>),
    additionalProperties:
        CustomerAuthResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : CustomerAuthResponse._readExtras(
            CustomerAuthResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$CustomerAuthResponseToJson(
  CustomerAuthResponse instance,
) => <String, dynamic>{
  'accessToken': instance.accessToken,
  'accessTokenExpiresAt': ?CustomerAuthResponse._write_accessTokenExpiresAt(
    instance.accessTokenExpiresAt,
  ),
  'refreshToken': instance.refreshToken,
  'refreshTokenExpiresAt': ?CustomerAuthResponse._write_refreshTokenExpiresAt(
    instance.refreshTokenExpiresAt,
  ),
  'customer': instance.customer.toJson(),
};
