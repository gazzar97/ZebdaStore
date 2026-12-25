// GENERATED CODE - DO NOT MODIFY BY HAND
// coverage:ignore-file
// ignore_for_file: type=lint, type=warning, deprecated_member_use, deprecated_member_use_from_same_package
// ignore_for_file: unused_element, deprecated_member_use, deprecated_member_use_from_same_package, use_function_type_syntax_for_parameters, unnecessary_const, avoid_init_to_null, invalid_override_different_default_values_named, prefer_expression_function_bodies, annotate_overrides, invalid_annotation_target, unnecessary_question_mark

part of 'group_order_response.dart';

// **************************************************************************
// FreezedGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// dart format off
T _$identity<T>(T value) => value;
/// @nodoc
mixin _$GroupOrderResponse {


/// Create a copy of GroupOrderResponse
/// with the given fields replaced by the non-null parameter values.
@JsonKey(includeFromJson: false, includeToJson: false)
@pragma('vm:prefer-inline')
$GroupOrderResponseCopyWith<GroupOrderResponse> get copyWith => _$GroupOrderResponseCopyWithImpl<GroupOrderResponse>(this as GroupOrderResponse, _$identity);



@override
bool operator ==(Object other) {
  final _this = this as GroupOrderResponse;
  return identical(this, other) || (other.runtimeType == runtimeType&&other is GroupOrderResponse&&(identical(other.id, _this.id) || other.id == _this.id)&&(identical(other.status, _this.status) || other.status == _this.status)&&(identical(other.inviteCode, _this.inviteCode) || other.inviteCode == _this.inviteCode)&&(identical(other.inviteUrl, _this.inviteUrl) || other.inviteUrl == _this.inviteUrl)&&(identical(other.expiresAt, _this.expiresAt) || other.expiresAt == _this.expiresAt)&&(identical(other.secondsRemaining, _this.secondsRemaining) || other.secondsRemaining == _this.secondsRemaining)&&(identical(other.campaign, _this.campaign) || other.campaign == _this.campaign)&&(identical(other.organiser, _this.organiser) || other.organiser == _this.organiser)&&(identical(other.viewerRole, _this.viewerRole) || other.viewerRole == _this.viewerRole)&&(identical(other.viewerMemberId, _this.viewerMemberId) || other.viewerMemberId == _this.viewerMemberId)&&(identical(other.canManage, _this.canManage) || other.canManage == _this.canManage)&&(identical(other.memberCount, _this.memberCount) || other.memberCount == _this.memberCount)&&(identical(other.maxMembers, _this.maxMembers) || other.maxMembers == _this.maxMembers)&&const DeepCollectionEquality().equals(other.members, _this.members)&&(identical(other.reward, _this.reward) || other.reward == _this.reward)&&(identical(other.totals, _this.totals) || other.totals == _this.totals)&&(identical(other.organiserLimitReached, _this.organiserLimitReached) || other.organiserLimitReached == _this.organiserLimitReached)&&(identical(other.noRewardText, _this.noRewardText) || other.noRewardText == _this.noRewardText)&&(identical(other.orderId, _this.orderId) || other.orderId == _this.orderId)&&(identical(other.orderStatus, _this.orderStatus) || other.orderStatus == _this.orderStatus)&&const DeepCollectionEquality().equals(other.additionalProperties, _this.additionalProperties));
}


@override
int get hashCode {
  final _this = this as GroupOrderResponse;
  return Object.hashAll([runtimeType,_this.id,_this.status,_this.inviteCode,_this.inviteUrl,_this.expiresAt,_this.secondsRemaining,_this.campaign,_this.organiser,_this.viewerRole,_this.viewerMemberId,_this.canManage,_this.memberCount,_this.maxMembers,const DeepCollectionEquality().hash(_this.members),_this.reward,_this.totals,_this.organiserLimitReached,_this.noRewardText,_this.orderId,_this.orderStatus,const DeepCollectionEquality().hash(_this.additionalProperties)]);
}

@override
String toString() {
  final _this = this as GroupOrderResponse;
  return 'GroupOrderResponse(id: ${_this.id}, status: ${_this.status}, inviteCode: ${_this.inviteCode}, inviteUrl: ${_this.inviteUrl}, expiresAt: ${_this.expiresAt}, secondsRemaining: ${_this.secondsRemaining}, campaign: ${_this.campaign}, organiser: ${_this.organiser}, viewerRole: ${_this.viewerRole}, viewerMemberId: ${_this.viewerMemberId}, canManage: ${_this.canManage}, memberCount: ${_this.memberCount}, maxMembers: ${_this.maxMembers}, members: ${_this.members}, reward: ${_this.reward}, totals: ${_this.totals}, organiserLimitReached: ${_this.organiserLimitReached}, noRewardText: ${_this.noRewardText}, orderId: ${_this.orderId}, orderStatus: ${_this.orderStatus}, additionalProperties: ${_this.additionalProperties})';
}


}

/// @nodoc
abstract mixin class $GroupOrderResponseCopyWith<$Res>  {
  factory $GroupOrderResponseCopyWith(GroupOrderResponse value, $Res Function(GroupOrderResponse) _then) = _$GroupOrderResponseCopyWithImpl;
@useResult
$Res call({
@JsonKey(required: true, disallowNullValue: true) String id,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderResponse._read_status, toJson: GroupOrderResponse._write_status) GroupOrderStatus status,@JsonKey(required: true, disallowNullValue: true) String inviteCode,@JsonKey(required: true) String? inviteUrl,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderResponse._read_expiresAt, toJson: GroupOrderResponse._write_expiresAt) DateTime expiresAt,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderResponse._read_secondsRemaining, toJson: GroupOrderResponse._write_secondsRemaining) int secondsRemaining,@JsonKey(required: true, disallowNullValue: true) GroupCampaign campaign,@JsonKey(required: true, disallowNullValue: true) GroupOrganiser organiser,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderResponse._read_viewerRole, toJson: GroupOrderResponse._write_viewerRole) GroupMemberRole viewerRole,@JsonKey(required: true, disallowNullValue: true) String viewerMemberId,@JsonKey(required: true, disallowNullValue: true) bool canManage,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderResponse._read_memberCount, toJson: GroupOrderResponse._write_memberCount) int memberCount,@JsonKey(required: true, disallowNullValue: true, fromJson: GroupOrderResponse._read_maxMembers, toJson: GroupOrderResponse._write_maxMembers) int maxMembers,@JsonKey(required: true, disallowNullValue: true) List<GroupMember> members,@JsonKey(required: true) GroupReward? reward,@JsonKey(required: true) GroupTotals? totals,@JsonKey(required: true) bool? organiserLimitReached,@JsonKey(required: true) String? noRewardText,@JsonKey(required: true) String? orderId,@JsonKey(required: true, fromJson: GroupOrderResponse._read_orderStatus, toJson: GroupOrderResponse._write_orderStatus) OrderStatus? orderStatus,@JsonKey(readValue: GroupOrderResponse._extras, fromJson: GroupOrderResponse._readExtras, includeToJson: false) Map<String, Object?> additionalProperties
});


$GroupCampaignCopyWith<$Res> get campaign;$GroupOrganiserCopyWith<$Res> get organiser;$GroupRewardCopyWith<$Res>? get reward;$GroupTotalsCopyWith<$Res>? get totals;

}
/// @nodoc
class _$GroupOrderResponseCopyWithImpl<$Res>
    implements $GroupOrderResponseCopyWith<$Res> {
  _$GroupOrderResponseCopyWithImpl(this._self, this._then);

  final GroupOrderResponse _self;
  final $Res Function(GroupOrderResponse) _then;

/// Create a copy of GroupOrderResponse
/// with the given fields replaced by the non-null parameter values.
@pragma('vm:prefer-inline') @override $Res call({Object? id = null,Object? status = null,Object? inviteCode = null,Object? inviteUrl = freezed,Object? expiresAt = null,Object? secondsRemaining = null,Object? campaign = null,Object? organiser = null,Object? viewerRole = null,Object? viewerMemberId = null,Object? canManage = null,Object? memberCount = null,Object? maxMembers = null,Object? members = null,Object? reward = freezed,Object? totals = freezed,Object? organiserLimitReached = freezed,Object? noRewardText = freezed,Object? orderId = freezed,Object? orderStatus = freezed,Object? additionalProperties = null,}) {
  return _then(GroupOrderResponse(
id: null == id ? _self.id : id // ignore: cast_nullable_to_non_nullable
as String,status: null == status ? _self.status : status // ignore: cast_nullable_to_non_nullable
as GroupOrderStatus,inviteCode: null == inviteCode ? _self.inviteCode : inviteCode // ignore: cast_nullable_to_non_nullable
as String,inviteUrl: freezed == inviteUrl ? _self.inviteUrl : inviteUrl // ignore: cast_nullable_to_non_nullable
as String?,expiresAt: null == expiresAt ? _self.expiresAt : expiresAt // ignore: cast_nullable_to_non_nullable
as DateTime,secondsRemaining: null == secondsRemaining ? _self.secondsRemaining : secondsRemaining // ignore: cast_nullable_to_non_nullable
as int,campaign: null == campaign ? _self.campaign : campaign // ignore: cast_nullable_to_non_nullable
as GroupCampaign,organiser: null == organiser ? _self.organiser : organiser // ignore: cast_nullable_to_non_nullable
as GroupOrganiser,viewerRole: null == viewerRole ? _self.viewerRole : viewerRole // ignore: cast_nullable_to_non_nullable
as GroupMemberRole,viewerMemberId: null == viewerMemberId ? _self.viewerMemberId : viewerMemberId // ignore: cast_nullable_to_non_nullable
as String,canManage: null == canManage ? _self.canManage : canManage // ignore: cast_nullable_to_non_nullable
as bool,memberCount: null == memberCount ? _self.memberCount : memberCount // ignore: cast_nullable_to_non_nullable
as int,maxMembers: null == maxMembers ? _self.maxMembers : maxMembers // ignore: cast_nullable_to_non_nullable
as int,members: null == members ? _self.members : members // ignore: cast_nullable_to_non_nullable
as List<GroupMember>,reward: freezed == reward ? _self.reward : reward // ignore: cast_nullable_to_non_nullable
as GroupReward?,totals: freezed == totals ? _self.totals : totals // ignore: cast_nullable_to_non_nullable
as GroupTotals?,organiserLimitReached: freezed == organiserLimitReached ? _self.organiserLimitReached : organiserLimitReached // ignore: cast_nullable_to_non_nullable
as bool?,noRewardText: freezed == noRewardText ? _self.noRewardText : noRewardText // ignore: cast_nullable_to_non_nullable
as String?,orderId: freezed == orderId ? _self.orderId : orderId // ignore: cast_nullable_to_non_nullable
as String?,orderStatus: freezed == orderStatus ? _self.orderStatus : orderStatus // ignore: cast_nullable_to_non_nullable
as OrderStatus?,additionalProperties: null == additionalProperties ? _self.additionalProperties : additionalProperties // ignore: cast_nullable_to_non_nullable
as Map<String, Object?>,
  ));
}
/// Create a copy of GroupOrderResponse
/// with the given fields replaced by the non-null parameter values.
@override
@pragma('vm:prefer-inline')
$GroupCampaignCopyWith<$Res> get campaign {
  
  return $GroupCampaignCopyWith<$Res>(_self.campaign, (value) {
    return _then(_self.copyWith(campaign: value));
  });
}/// Create a copy of GroupOrderResponse
/// with the given fields replaced by the non-null parameter values.
@override
@pragma('vm:prefer-inline')
$GroupOrganiserCopyWith<$Res> get organiser {
  
  return $GroupOrganiserCopyWith<$Res>(_self.organiser, (value) {
    return _then(_self.copyWith(organiser: value));
  });
}/// Create a copy of GroupOrderResponse
/// with the given fields replaced by the non-null parameter values.
@override
@pragma('vm:prefer-inline')
$GroupRewardCopyWith<$Res>? get reward {
    if (_self.reward == null) {
    return null;
  }

  return $GroupRewardCopyWith<$Res>(_self.reward!, (value) {
    return _then(_self.copyWith(reward: value));
  });
}/// Create a copy of GroupOrderResponse
/// with the given fields replaced by the non-null parameter values.
@override
@pragma('vm:prefer-inline')
$GroupTotalsCopyWith<$Res>? get totals {
    if (_self.totals == null) {
    return null;
  }

  return $GroupTotalsCopyWith<$Res>(_self.totals!, (value) {
    return _then(_self.copyWith(totals: value));
  });
}
}


/// Adds pattern-matching-related methods to [GroupOrderResponse].
extension GroupOrderResponsePatterns on GroupOrderResponse {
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
