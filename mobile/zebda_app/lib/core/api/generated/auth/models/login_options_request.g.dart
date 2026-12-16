// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'login_options_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

LoginOptionsRequest _$LoginOptionsRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['phone'],
    disallowNullValues: const ['phone'],
  );
  return LoginOptionsRequest(
    phone: json['phone'] as String,
    additionalProperties:
        LoginOptionsRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : LoginOptionsRequest._readExtras(
            LoginOptionsRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$LoginOptionsRequestToJson(
  LoginOptionsRequest instance,
) => <String, dynamic>{'phone': instance.phone};
