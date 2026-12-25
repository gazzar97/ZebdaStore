// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'group_current_tier.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$GroupCurrentTier {


/// Create a copy of GroupCurrentTier
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$GroupCurrentTierCopyWith<GroupCurrentTier> get copyWith => _$GroupCurrentTierCopyWithImpl<GroupCurrentTier>(this as GroupCurrentTier, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as GroupCurrentTier;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is GroupCurrentTier&&(identical(other.qualifyingMembers, _this.qualifyingMembers) || other.qualifyingMembers == _this.qualifyingMembers)&&(identical(other.text, _this.text) || other.text == _this.text)&&(identical(other.estimatedAmount, _this.estimatedAmount) || other.estimatedAmount == _this.estimatedAmount)&&(identical(other.kind, _this.kind) || other.kind == _this.kind)&&(identical(other.noteText, _this.noteText) || other.noteText == _this.noteText)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as GroupCurrentTier;
  return Object.hash(runtimeType,_this.qualifyingMembers,_this.text,_this.estimatedAmount,_this.kind,_this.noteText,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as GroupCurrentTier;
  return 'GroupCurrentTier(qualifyingMembers: ${_this.qualifyingMembers}, text: ${_this.text}, estimatedAmount: ${_this.estimatedAmount}, kind: ${_this.kind}, noteText: ${_this.noteText}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $GroupCurrentTierCopyWith<$Res>  {
  factory $GroupCurrentTierCopyWith(GroupCurrentTier value, $Res Function(GroupCurrentTier) _then) = _$GroupCurrentTierCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true, fromJson: GroupCurrentTier._read_qualifyingMembers, toJson: GroupCurrentTier._write_qualifyingMembers) int qualifyingMembers,@JsonKey(required: true, disallowNullValue: true) String text,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupCurrentTier._read_estimatedAmount, toJson: GroupCurrentTier._write_estimatedAmount) int estimatedAmount,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupCurrentTier._read_kind, toJson: GroupCurrentTier._write_kind) RewardKind kind,@JsonKey(required: true) String? noteText,@JsonKey(readValue: GroupCurrentTier._extras, fromJson: GroupCurrentTier._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$GroupCurrentTierCopyWithImpl<$Res>
    implements $GroupCurrentTierCopyWith<$Res> {
  _$GroupCurrentTierCopyWithImpl(this._self, this._then);

  final GroupCurrentTier _self;
  final $Res Function(GroupCurrentTier) _then;

/// Create a copy of GroupCurrentTier
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? qualifyingMembers = null,Object? text = null,Object? estimatedAmount = null,Object? kind = null,Object? noteText = freezed,Object? additionalProperties = null,}) {
  return _then(GroupCurrentTier(
qualifyingMembers: null == qualifyingMembers ? _self.qualifyingMembers : qualifyingMembers // ignore: cast_nullable_to_non_nullable
as int,text: null == text ? _self.text : text // ignore: cast_nullable_to_non_nullable
as String,estimatedAmount: null == estimatedAmount ? _self.estimatedAmount : estimatedAmount // ignore: cast_nullable_to_non_nullable
as int,kind: null == kind ? _self.kind : kind // ignore: cast_nullable_to_non_nullable
as RewardKind,noteText: freezed == noteText ? _self.noteText : noteText // ignore: cast_nullable_to_non_nullable
as String?,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [GroupCurrentTier].
extension GroupCurrentTierPatterns on GroupCurrentTier {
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
