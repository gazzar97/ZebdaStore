// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'auth_customer.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AuthCustomer _$AuthCustomerFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'fullName',
      'profileComplete',
      'isNew',
      'passwordSet',
    ],
    disallowNullValues: const ['id', 'profileComplete', 'isNew', 'passwordSet'],
  );
  return AuthCustomer(
    id: json['id'] as String,
    fullName: json['fullName'] as String?,
    profileComplete: json['profileComplete'] as bool,
    isNew: json['isNew'] as bool,
    passwordSet: json['passwordSet'] as bool,
    additionalProperties:
        AuthCustomer._extras(json, 'additionalProperties') == null
        ? const {}
        : AuthCustomer._readExtras(
            AuthCustomer._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$AuthCustomerToJson(AuthCustomer instance) =>
    <String, dynamic>{
      'id': instance.id,
      'fullName': instance.fullName,
      'profileComplete': instance.profileComplete,
      'isNew': instance.isNew,
      'passwordSet': instance.passwordSet,
    };
