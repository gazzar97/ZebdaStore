// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'order_address_response.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$OrderAddressResponse {


/// Create a copy of OrderAddressResponse
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$OrderAddressResponseCopyWith<OrderAddressResponse> get copyWith => _$OrderAddressResponseCopyWithImpl<OrderAddressResponse>(this as OrderAddressResponse, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as OrderAddressResponse;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is OrderAddressResponse&&(identical(other.label, _this.label) || other.label == _this.label)&&(identical(other.governorate, _this.governorate) || other.governorate == _this.governorate)&&(identical(other.cityArea, _this.cityArea) || other.cityArea == _this.cityArea)&&(identical(other.street, _this.street) || other.street == _this.street)&&(identical(other.building, _this.building) || other.building == _this.building)&&(identical(other.floor, _this.floor) || other.floor == _this.floor)&&(identical(other.apartment, _this.apartment) || other.apartment == _this.apartment)&&(identical(other.landmark, _this.landmark) || other.landmark == _this.landmark)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as OrderAddressResponse;
  return Object.hash(runtimeType,_this.label,_this.governorate,_this.cityArea,_this.street,_this.building,_this.floor,_this.apartment,_this.landmark,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as OrderAddressResponse;
  return 'OrderAddressResponse(label: ${_this.label}, governorate: ${_this.governorate}, cityArea: ${_this.cityArea}, street: ${_this.street}, building: ${_this.building}, floor: ${_this.floor}, apartment: ${_this.apartment}, landmark: ${_this.landmark}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $OrderAddressResponseCopyWith<$Res>  {
  factory $OrderAddressResponseCopyWith(OrderAddressResponse value, $Res Function(OrderAddressResponse) _then) = _$OrderAddressResponseCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String label,@JsonKey(required: true, disallowNullValue: true) String governorate,@JsonKey(required: true, disallowNullValue: true) String cityArea,@JsonKey(required: true) String? street,@JsonKey(required: true) String? building,@JsonKey(required: true) String? floor,@JsonKey(required: true) String? apartment,@JsonKey(required: true) String? landmark,@JsonKey(readValue: OrderAddressResponse._extras, fromJson: OrderAddressResponse._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$OrderAddressResponseCopyWithImpl<$Res>
    implements $OrderAddressResponseCopyWith<$Res> {
  _$OrderAddressResponseCopyWithImpl(this._self, this._then);

  final OrderAddressResponse _self;
  final $Res Function(OrderAddressResponse) _then;

/// Create a copy of OrderAddressResponse
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? label = null,Object? governorate = null,Object? cityArea = null,Object? street = freezed,Object? building = freezed,Object? floor = freezed,Object? apartment = freezed,Object? landmark = freezed,Object? additionalProperties = null,}) {
  return _then(OrderAddressResponse(
label: null == label ? _self.label : label // ignore: cast_nullable_to_non_nullable
as String,governorate: null == governorate ? _self.governorate : governorate // ignore: cast_nullable_to_non_nullable
as String,cityArea: null == cityArea ? _self.cityArea : cityArea // ignore: cast_nullable_to_non_nullable
as String,street: freezed == street ? _self.street : street // ignore: cast_nullable_to_non_nullable
as String?,building: freezed == building ? _self.building : building // ignore: cast_nullable_to_non_nullable
as String?,floor: freezed == floor ? _self.floor : floor // ignore: cast_nullable_to_non_nullable
as String?,apartment: freezed == apartment ? _self.apartment : apartment // ignore: cast_nullable_to_non_nullable
as String?,landmark: freezed == landmark ? _self.landmark : landmark // ignore: cast_nullable_to_non_nullable
as String?,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [OrderAddressResponse].
extension OrderAddressResponsePatterns on OrderAddressResponse {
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
