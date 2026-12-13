// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'address_request.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$AddressRequest {


/// Create a copy of AddressRequest
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$AddressRequestCopyWith<AddressRequest> get copyWith => _$AddressRequestCopyWithImpl<AddressRequest>(this as AddressRequest, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as AddressRequest;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is AddressRequest&&(identical(other.label, _this.label) || other.label == _this.label)&&(identical(other.governorate, _this.governorate) || other.governorate == _this.governorate)&&(identical(other.cityArea, _this.cityArea) || other.cityArea == _this.cityArea)&&(identical(other.street, _this.street) || other.street == _this.street)&&(identical(other.building, _this.building) || other.building == _this.building)&&(identical(other.floor, _this.floor) || other.floor == _this.floor)&&(identical(other.apartment, _this.apartment) || other.apartment == _this.apartment)&&(identical(other.landmark, _this.landmark) || other.landmark == _this.landmark)&&(identical(other.latitude, _this.latitude) || other.latitude == _this.latitude)&&(identical(other.longitude, _this.longitude) || other.longitude == _this.longitude)&&(identical(other.isDefault, _this.isDefault) || other.isDefault == _this.isDefault)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as AddressRequest;
  return Object.hash(runtimeType,_this.label,_this.governorate,_this.cityArea,_this.street,_this.building,_this.floor,_this.apartment,_this.landmark,_this.latitude,_this.longitude,_this.isDefault,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as AddressRequest;
  return 'AddressRequest(label: ${_this.label}, governorate: ${_this.governorate}, cityArea: ${_this.cityArea}, street: ${_this.street}, building: ${_this.building}, floor: ${_this.floor}, apartment: ${_this.apartment}, landmark: ${_this.landmark}, latitude: ${_this.latitude}, longitude: ${_this.longitude}, isDefault: ${_this.isDefault}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $AddressRequestCopyWith<$Res>  {
  factory $AddressRequestCopyWith(AddressRequest value, $Res Function(AddressRequest) _then) = _$AddressRequestCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String label,@JsonKey(required: true, disallowNullValue: true) String governorate,@JsonKey(required: true, disallowNullValue: true) String cityArea,@JsonKey(required: true, disallowNullValue: true) String street,@JsonKey(includeIfNull: false) String? building,@JsonKey(includeIfNull: false) String? floor,@JsonKey(includeIfNull: false) String? apartment,@JsonKey(includeIfNull: false) String? landmark,@JsonKey(includeIfNull: false) num? latitude,@JsonKey(includeIfNull: false) num? longitude,@JsonKey(disallowNullValue: true, readValue: AddressRequest._presentValue, fromJson: AddressRequest._read_isDefault, toJson: AddressRequest._write_isDefault) bool isDefault,@JsonKey(readValue: AddressRequest._extras, fromJson: AddressRequest._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$AddressRequestCopyWithImpl<$Res>
    implements $AddressRequestCopyWith<$Res> {
  _$AddressRequestCopyWithImpl(this._self, this._then);

  final AddressRequest _self;
  final $Res Function(AddressRequest) _then;

/// Create a copy of AddressRequest
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? label = null,Object? governorate = null,Object? cityArea = null,Object? street = null,Object? building = freezed,Object? floor = freezed,Object? apartment = freezed,Object? landmark = freezed,Object? latitude = freezed,Object? longitude = freezed,Object? isDefault = null,Object? additionalProperties = null,}) {
  return _then(AddressRequest(
label: null == label ? _self.label : label // ignore: cast_nullable_to_non_nullable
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
as bool,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [AddressRequest].
extension AddressRequestPatterns on AddressRequest {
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
