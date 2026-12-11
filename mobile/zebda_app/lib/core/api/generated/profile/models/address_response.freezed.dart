// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'address_response.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$AddressResponse {


/// Create a copy of AddressResponse
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$AddressResponseCopyWith<AddressResponse> get copyWith => _$AddressResponseCopyWithImpl<AddressResponse>(this as AddressResponse, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as AddressResponse;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is AddressResponse&&(identical(other.id, _this.id) || other.id == _this.id)&&(identical(other.label, _this.label) || other.label == _this.label)&&(identical(other.governorate, _this.governorate) || other.governorate == _this.governorate)&&(identical(other.cityArea, _this.cityArea) || other.cityArea == _this.cityArea)&&(identical(other.street, _this.street) || other.street == _this.street)&&(identical(other.building, _this.building) || other.building == _this.building)&&(identical(other.floor, _this.floor) || other.floor == _this.floor)&&(identical(other.apartment, _this.apartment) || other.apartment == _this.apartment)&&(identical(other.landmark, _this.landmark) || other.landmark == _this.landmark)&&(identical(other.latitude, _this.latitude) || other.latitude == _this.latitude)&&(identical(other.longitude, _this.longitude) || other.longitude == _this.longitude)&&(identical(other.isDefault, _this.isDefault) || other.isDefault == _this.isDefault)&&(identical(other.createdAt, _this.createdAt) || other.createdAt == _this.createdAt)&&(identical(other.updatedAt, _this.updatedAt) || other.updatedAt == _this.updatedAt)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as AddressResponse;
  return Object.hash(runtimeType,_this.id,_this.label,_this.governorate,_this.cityArea,_this.street,_this.building,_this.floor,_this.apartment,_this.landmark,_this.latitude,_this.longitude,_this.isDefault,_this.createdAt,_this.updatedAt,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as AddressResponse;
  return 'AddressResponse(id: ${_this.id}, label: ${_this.label}, governorate: ${_this.governorate}, cityArea: ${_this.cityArea}, street: ${_this.street}, building: ${_this.building}, floor: ${_this.floor}, apartment: ${_this.apartment}, landmark: ${_this.landmark}, latitude: ${_this.latitude}, longitude: ${_this.longitude}, isDefault: ${_this.isDefault}, createdAt: ${_this.createdAt}, updatedAt: ${_this.updatedAt}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $AddressResponseCopyWith<$Res>  {
  factory $AddressResponseCopyWith(AddressResponse value, $Res Function(AddressResponse) _then) = _$AddressResponseCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String id,@JsonKey(required: true, disallowNullValue: true) String label,@JsonKey(required: true, disallowNullValue: true) String governorate,@JsonKey(required: true, disallowNullValue: true) String cityArea,@JsonKey(required: true, disallowNullValue: true) String street,@JsonKey(required: true) String? building,@JsonKey(required: true) String? floor,@JsonKey(required: true) String? apartment,@JsonKey(required: true) String? landmark,@JsonKey(required: true) num? latitude,@JsonKey(required: true) num? longitude,@JsonKey(required: true, disallowNullValue: true) bool isDefault,@JsonKey(required: true, disallowNullValue: true, fromJson: AddressResponse._read_createdAt, toJson: AddressResponse._write_createdAt) DateTime createdAt,@JsonKey(required: true, disallowNullValue: true, fromJson: AddressResponse._read_updatedAt, toJson: AddressResponse._write_updatedAt) DateTime updatedAt,@JsonKey(readValue: AddressResponse._extras, fromJson: AddressResponse._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$AddressResponseCopyWithImpl<$Res>
    implements $AddressResponseCopyWith<$Res> {
  _$AddressResponseCopyWithImpl(this._self, this._then);

  final AddressResponse _self;
  final $Res Function(AddressResponse) _then;

/// Create a copy of AddressResponse
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? id = null,Object? label = null,Object? governorate = null,Object? cityArea = null,Object? street = null,Object? building = freezed,Object? floor = freezed,Object? apartment = freezed,Object? landmark = freezed,Object? latitude = freezed,Object? longitude = freezed,Object? isDefault = null,Object? createdAt = null,Object? updatedAt = null,Object? additionalProperties = null,}) {
  return _then(AddressResponse(
id: null == id ? _self.id : id // ignore: cast_nullable_to_non_nullable
as String,label: null == label ? _self.label : label // ignore: cast_nullable_to_non_nullable
as String,governorate: null == governorate ? _self.governorate : governorate // ignore: cast_nullable_to_non_nullable
as String,cityArea: null == cityArea ? _self.cityArea : cityArea // ignore: cast_nullable_to_non_nullable
as String,street: null == street ? _self.street : street // ignore: cast_nullable_to_non_nullable
as String,building: freezed == building ? _self.building : building // ignore: cast_nullable_to_non_nullable
as String?,floor: freezed == floor ? _self.floor : floor // ignore: cast_nullable_to_non_nullable
as String?,apartment: freezed == apartment ? _self.apartment : apartment // ignore: cast_nullable_to_non_nullable
as String?,landmark: freezed == landmark ? _self.landmark : landmark // ignore: cast_nullable_to_non_nullable
as String?,latitude: freezed == latitude ? _self.latitude : latitude // ignore: cast_nullable_to_non_nullable
as num?,longitude: freezed == longitude ? _self.longitude : longitude // ignore: cast_nullable_to_non_nullable
as num?,isDefault: null == isDefault ? _self.isDefault : isDefault // ignore: cast_nullable_to_non_nullable
as bool,createdAt: null == createdAt ? _self.createdAt : createdAt // ignore: cast_nullable_to_non_nullable
as DateTime,updatedAt: null == updatedAt ? _self.updatedAt : updatedAt // ignore: cast_nullable_to_non_nullable
as DateTime,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [AddressResponse].
extension AddressResponsePatterns on AddressResponse {
/// A variant of `map` that fallback to returning `orElse`.
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case final Subclass value:
///     return ...;
///   case _:
///     return orElse();
/// }
/// ```

@optionalTypeArgs TResult maybeMap<TResult extends Object?>({required TResult orElse(),}){
final _that = this;
switch (_that) {
case _:
  return orElse();

}
}
/// A `switch`-like method, using callbacks.
///
/// Callbacks receives the raw object, upcasted.
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case final Subclass value:
///     return ...;
///   case final Subclass2 value:
///     return ...;
/// }
/// ```

@optionalTypeArgs TResult map<TResult extends Object?>(){
final _that = this;
switch (_that) {
case _:
  throw StateError('Unexpected subclass');

}
}
/// A variant of `map` that fallback to returning `null`.
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case final Subclass value:
///     return ...;
///   case _:
///     return null;
/// }
/// ```

@optionalTypeArgs TResult? mapOrNull<TResult extends Object?>(){
final _that = this;
switch (_that) {
case _:
  return null;

}
}
/// A variant of `when` that fallback to an `orElse` callback.
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case Subclass(:final field):
///     return ...;
///   case _:
///     return orElse();
/// }
/// ```

@optionalTypeArgs TResult maybeWhen<TResult extends Object?>({required TResult orElse(),}) {final _that = this;
switch (_that) {
case _:
  return orElse();

}
}
/// A `switch`-like method, using callbacks.
///
/// As opposed to `map`, this offers destructuring.
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case Subclass(:final field):
///     return ...;
///   case Subclass2(:final field2):
///     return ...;
/// }
/// ```

@optionalTypeArgs TResult when<TResult extends Object?>() {final _that = this;
switch (_that) {
case _:
  throw StateError('Unexpected subclass');

}
}
/// A variant of `when` that fallback to returning `null`
///
/// It is equivalent to doing:
/// ```dart
/// switch (sealedClass) {
///   case Subclass(:final field):
///     return ...;
///   case _:
///     return null;
/// }
/// ```

@optionalTypeArgs TResult? whenOrNull<TResult extends Object?>() {final _that = this;
switch (_that) {
case _:
  return null;

}
}

}

// dart format on
