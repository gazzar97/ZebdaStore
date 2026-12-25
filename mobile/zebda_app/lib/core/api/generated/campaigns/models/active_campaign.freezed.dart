// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'active_campaign.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$ActiveCampaign {


/// Create a copy of ActiveCampaign
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$ActiveCampaignCopyWith<ActiveCampaign> get copyWith => _$ActiveCampaignCopyWithImpl<ActiveCampaign>(this as ActiveCampaign, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as ActiveCampaign;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is ActiveCampaign&&(identical(other.id, _this.id) || other.id == _this.id)&&(identical(other.title, _this.title) || other.title == _this.title)&&(identical(other.description, _this.description) || other.description == _this.description)&&(identical(other.bannerUrl, _this.bannerUrl) || other.bannerUrl == _this.bannerUrl)&&(identical(other.participationRuleText, _this.participationRuleText) || other.participationRuleText == _this.participationRuleText)&&const DeepCollectionEquality().equals(other.tiers, _this.tiers)&&(identical(other.inviteeRewardText, _this.inviteeRewardText) || other.inviteeRewardText == _this.inviteeRewardText)&&(identical(other.joinWindowMinutes, _this.joinWindowMinutes) || other.joinWindowMinutes == _this.joinWindowMinutes)&&(identical(other.maxMembers, _this.maxMembers) || other.maxMembers == _this.maxMembers)&&(identical(other.endsAt, _this.endsAt) || other.endsAt == _this.endsAt)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as ActiveCampaign;
  return Object.hash(runtimeType,_this.id,_this.title,_this.description,_this.bannerUrl,_this.participationRuleText,const DeepCollectionEquality().hash(_this.tiers),_this.inviteeRewardText,_this.joinWindowMinutes,_this.maxMembers,_this.endsAt,const DeepCollectionEquality().hash(_this.additionalProperties));
}

@override
String toString() {
  final _this = this as ActiveCampaign;
  return 'ActiveCampaign(id: ${_this.id}, title: ${_this.title}, description: ${_this.description}, bannerUrl: ${_this.bannerUrl}, participationRuleText: ${_this.participationRuleText}, tiers: ${_this.tiers}, inviteeRewardText: ${_this.inviteeRewardText}, joinWindowMinutes: ${_this.joinWindowMinutes}, maxMembers: ${_this.maxMembers}, endsAt: ${_this.endsAt}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $ActiveCampaignCopyWith<$Res>  {
  factory $ActiveCampaignCopyWith(ActiveCampaign value, $Res Function(ActiveCampaign) _then) = _$ActiveCampaignCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String id,@JsonKey(required: true, disallowNullValue: true) String title,@JsonKey(required: true, disallowNullValue: true) String description,@JsonKey(required: true) String? bannerUrl,@JsonKey(required: true, disallowNullValue: true) String participationRuleText,@JsonKey(required: true, disallowNullValue: true) List<ActiveCampaignTier> tiers,@JsonKey(required: true) String? inviteeRewardText,@JsonKey(required: true, disallowNullValue: true, fromJson: ActiveCampaign._read_joinWindowMinutes, toJson: ActiveCampaign._write_joinWindowMinutes) int joinWindowMinutes,@JsonKey(required: true, disallowNullValue: true, fromJson: ActiveCampaign._read_maxMembers, toJson: ActiveCampaign._write_maxMembers) int maxMembers,@JsonKey(required: true, disallowNullValue: true, fromJson: ActiveCampaign._read_endsAt, toJson: ActiveCampaign._write_endsAt) DateTime endsAt,@JsonKey(readValue: ActiveCampaign._extras, fromJson: ActiveCampaign._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});




}
/// @nodoc
class _$ActiveCampaignCopyWithImpl<$Res>
    implements $ActiveCampaignCopyWith<$Res> {
  _$ActiveCampaignCopyWithImpl(this._self, this._then);

  final ActiveCampaign _self;
  final $Res Function(ActiveCampaign) _then;

/// Create a copy of ActiveCampaign
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? id = null,Object? title = null,Object? description = null,Object? bannerUrl = freezed,Object? participationRuleText = null,Object? tiers = null,Object? inviteeRewardText = freezed,Object? joinWindowMinutes = null,Object? maxMembers = null,Object? endsAt = null,Object? additionalProperties = null,}) {
  return _then(ActiveCampaign(
id: null == id ? _self.id : id // ignore: cast_nullable_to_non_nullable
as String,title: null == title ? _self.title : title // ignore: cast_nullable_to_non_nullable
as String,description: null == description ? _self.description : description // ignore: cast_nullable_to_non_nullable
as String,bannerUrl: freezed == bannerUrl ? _self.bannerUrl : bannerUrl // ignore: cast_nullable_to_non_nullable
as String?,participationRuleText: null == participationRuleText ? _self.participationRuleText : participationRuleText // ignore: cast_nullable_to_non_nullable
as String,tiers: null == tiers ? _self.tiers : tiers // ignore: cast_nullable_to_non_nullable
as List<ActiveCampaignTier>,inviteeRewardText: freezed == inviteeRewardText ? _self.inviteeRewardText : inviteeRewardText // ignore: cast_nullable_to_non_nullable
as String?,joinWindowMinutes: null == joinWindowMinutes ? _self.joinWindowMinutes : joinWindowMinutes // ignore: cast_nullable_to_non_nullable
as int,maxMembers: null == maxMembers ? _self.maxMembers : maxMembers // ignore: cast_nullable_to_non_nullable
as int,endsAt: null == endsAt ? _self.endsAt : endsAt // ignore: cast_nullable_to_non_nullable
as DateTime,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}

}


/// Adds pattern-matching-related methods to [ActiveCampaign].
extension ActiveCampaignPatterns on ActiveCampaign {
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
