// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'my_rewards_response.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$MyRewardsResponse {


/// Create a copy of MyRewardsResponse
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$MyRewardsResponseCopyWith<MyRewardsResponse> get copyWith => _$MyRewardsResponseCopyWithImpl<MyRewardsResponse>(this as MyRewardsResponse, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as MyRewardsResponse;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is MyRewardsResponse&&(identical(other.available, _this.available) || other.available == _this.available)&&(identical(other.pending, _this.pending) || other.pending == _this.pending)&&const DeepCollectionEquality().equals(other.expiringSoon, _this.expiringSoon)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as MyRewardsResponse;
  return Object.hash(runtimeType,_this.available,_this.pending,const DeepCollectionEquality().hash(_this.expiringSoon),const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as MyRewardsResponse;
  return 'MyRewardsResponse(available: ${_this.available}, pending: ${_this.pending}, expiringSoon: ${_this.expiringSoon}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $MyRewardsResponseCopyWith<$Res>  {
  factory $MyRewardsResponseCopyWith(MyRewardsResponse value, $Res Function(MyRewardsResponse) _then) = _$MyRewardsResponseCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true, fromJson: MyRewardsResponse._read_available, toJson: MyRewardsResponse._write_available) int available,@JsonKey(required: true, disallowNullValue: true, fromJson: MyRewardsResponse._read_pending, toJson: MyRewardsResponse._write_pending) int pending,@JsonKey(required: true, disallowNullValue: true) List<ExpiringCredit> expiringSoon,@JsonKey(readValue: MyRewardsResponse._extras, fromJson: MyRewardsResponse._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$MyRewardsResponseCopyWithImpl<$Res>
    implements $MyRewardsResponseCopyWith<$Res> {
  _$MyRewardsResponseCopyWithImpl(this._self, this._then);

  final MyRewardsResponse _self;
  final $Res Function(MyRewardsResponse) _then;

/// Create a copy of MyRewardsResponse
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? available = null,Object? pending = null,Object? expiringSoon = null,Object? additionalProperties = null,}) {
  return _then(MyRewardsResponse(
available: null == available ? _self.available : available // ignore: cast_nullable_to_non_nullable
as int,pending: null == pending ? _self.pending : pending // ignore: cast_nullable_to_non_nullable
as int,expiringSoon: null == expiringSoon ? _self.expiringSoon : expiringSoon // ignore: cast_nullable_to_non_nullable
as List<ExpiringCredit>,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [MyRewardsResponse].
extension MyRewardsResponsePatterns on MyRewardsResponse {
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
