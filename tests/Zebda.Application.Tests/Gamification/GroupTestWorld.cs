using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Abstractions;
using Zebda.Application.Cart;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Groups;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Tests.Cart;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;
using CustomerCart = Zebda.Domain.Cart.Cart;

namespace Zebda.Application.Tests.Gamification;

/// <summary>
/// The group handlers with the real cart, line checks and aggregate, over in-memory rows. Rows are changed even when a handler
/// refuses later, so "nothing was stored" is <see cref="Saves"/> here and a rollback in the PostgreSQL tests.
/// </summary>
internal sealed class GroupTestWorld
{
    public static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    private readonly Dictionary<Guid, CustomerAccountStatus?> _accounts = [];
    private readonly Dictionary<Guid, CatalogVariantSnapshot> _products = [];
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICatalogVariantReader _catalog = Substitute.For<ICatalogVariantReader>();
    private int _codes;

    public GroupTestWorld()
    {
        var transaction = Substitute.For<IUnitOfWorkTransaction>();
        transaction.When(t => t.CommitAsync(Arg.Any<CancellationToken>())).Do(_ => Steps.Add("commit"));
        _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(transaction);
        _unitOfWork.When(u => u.SaveChangesAsync(Arg.Any<CancellationToken>())).Do(_ => Steps.Add("save"));

        var locks = Substitute.For<ICustomerLock>();
        locks.LockAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(c =>
        {
            Steps.Add("lock customer");
            return _accounts.GetValueOrDefault(c.Arg<Guid>(), CustomerAccountStatus.Active);
        });

        var campaigns = Substitute.For<ICampaignRepository>();
        campaigns.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(c => Campaigns.FirstOrDefault(x => x.Id == c.Arg<Guid>()));
        _catalog.GetSnapshotsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(c => _products.Values.Where(p => c.Arg<IReadOnlyCollection<Guid>>().Contains(p.VariantId)).ToList());
        Devices.GetSessionDeviceAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new SessionDevice(null, null));
        Orders.GetCustomersWithDeliveredOrderAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid>());
        Codes.Generate().Returns(_ => $"C{++_codes:D7}");

        var events = Substitute.For<IGamificationEventLog>();
        events.When(e => e.Add(Arg.Any<GamificationEvent>())).Do(c => Events.Add(c.Arg<GamificationEvent>()));

        var transfer = new CartTransfer(new Carts(this), Time);
        var lines = new OrderLineEvaluator(_catalog, Time, NullLogger<OrderLineEvaluator>.Instance);
        var locker = new GroupLocker(new Groups(this), locks, Time);
        var closer = new GroupCloser(transfer, events);
        var facts = new JoinFactsReader(Devices, Orders);
        CreateWith = groups => new(_unitOfWork, locker, campaigns, groups, transfer, closer, facts, Codes, events);
        Create = CreateWith(new Groups(this));
        Join = new(_unitOfWork, locker, new Groups(this), facts, events);
        SetItem = new(_unitOfWork, locker, _catalog, lines, events);
        RemoveItem = new(_unitOfWork, locker, events);
        RemoveMemberItem = new(_unitOfWork, locker, events);
        Leave = new(_unitOfWork, locker, events);
        RemoveMember = new(_unitOfWork, locker, events);
        Cancel = new(_unitOfWork, locker, closer);
        DeletionBlocker = new(new Groups(this), Time);
        Campaign = AddCampaign();
    }

    public FakeTimeProvider Time { get; } = new(Now);

    public List<string> Steps { get; } = [];

    public int Saves => Steps.Count(s => s == "save");

    public List<Campaign> Campaigns { get; } = [];

    public List<GroupOrder> Rows { get; } = [];

    public Dictionary<Guid, CustomerCart> CartRows { get; } = [];

    public List<GamificationEvent> Events { get; } = [];

    public IDeviceSignals Devices { get; } = Substitute.For<IDeviceSignals>();

    public ICustomerOrderHistory Orders { get; } = Substitute.For<ICustomerOrderHistory>();

    public IInviteCodeGenerator Codes { get; } = Substitute.For<IInviteCodeGenerator>();

    public Campaign Campaign { get; }

    public Guid Organiser { get; } = Guid.CreateVersion7();

    public Guid Sara { get; } = Guid.CreateVersion7();

    public Guid Omar { get; } = Guid.CreateVersion7();

    public CreateGroupOrderHandler Create { get; }

    /// <summary>With another repository, for what cannot be reached with rows.</summary>
    public Func<IGroupOrderRepository, CreateGroupOrderHandler> CreateWith { get; }

    public JoinGroupOrderHandler Join { get; }

    public SetGroupItemHandler SetItem { get; }

    public RemoveGroupItemHandler RemoveItem { get; }

    public RemoveGroupMemberItemHandler RemoveMemberItem { get; }

    public LeaveGroupOrderHandler Leave { get; }

    public RemoveGroupMemberHandler RemoveMember { get; }

    public CancelGroupOrderHandler Cancel { get; }

    public GroupDeletionBlocker DeletionBlocker { get; }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The 08 §3 example: two hours, five members, 100,000 piastres per member.</summary>
    public static CampaignRules Rules(int maxMembers = 5, long? maxMemberSubtotal = 100_000, ParticipationRule rule = ParticipationRule.MinMemberSubtotal) => new()
    {
        Version = 1,
        Participation = new() { Rule = rule, MinMemberSubtotal = 10_000, EligibleProductIds = [], EligibleCategoryIds = [], MinEligibleQuantity = 1 },
        Eligibility = new() { Invitees = InviteeEligibility.AnyCustomer, MaxRewardedGroupsPerOrganiser = 3, PeriodDays = 30, MaxTimesSamePairRewarded = 2 },
        Group = new() { JoinWindowMinutes = 120, MaxMembers = maxMembers, MaxMemberSubtotal = maxMemberSubtotal, MinQualifyingMembersToCheckout = 0 },
        OrganiserReward = new()
        {
            Kind = OrganiserRewardKind.Instant,
            ValueType = RewardValueType.Percent,
            Basis = RewardBasis.GroupSubtotal,
            Tiers = [new() { QualifyingMembers = 1, Value = 500 }],
            MaxAmount = 15_000,
            CreditExpiryDays = 90,
        },
        Stackable = true,
    };

    public Campaign AddCampaign(CampaignRules? rules = null, CampaignStatus status = CampaignStatus.Active)
    {
        var values = new CampaignValues("حملة", "اطلب مع صحابك", string.Empty, null, Now.AddDays(-1), Now.AddDays(30), 10, null, rules ?? Rules());
        var campaign = Campaign.Create(CampaignType.GroupOrder, values, Guid.CreateVersion7(), Now.AddDays(-2));
        if (status != CampaignStatus.Draft)
        {
            campaign.Activate(Now).IsSuccess.ShouldBeTrue();
        }

        if (status == CampaignStatus.Paused)
        {
            campaign.Pause(Now).IsSuccess.ShouldBeTrue();
        }

        Campaigns.Add(campaign);
        return campaign;
    }

    public void SetAccount(Guid customer, CustomerAccountStatus? status) => _accounts[customer] = status;

    public Guid Product(long price = 1_000, long? sale = null, int stock = 1_000, int? maxPerOrder = null, bool orderable = true, Guid? id = null)
    {
        var product = CartHandlerTests.Snapshot(id, stock, maxPerOrder, orderable, price: price, sale: sale);
        _products[product.VariantId] = product;
        return product.VariantId;
    }

    public void ForgetProduct(Guid variant) => _products.Remove(variant);

    public void FillCart(Guid customer, params (Guid Variant, int Quantity)[] lines)
    {
        var cart = CartRows.TryGetValue(customer, out var known) ? known : CartRows[customer] = CustomerCart.Create(customer, Now);
        foreach (var (variant, quantity) in lines)
        {
            cart.SetQuantity(variant, quantity, Time.GetUtcNow()).IsSuccess.ShouldBeTrue();
        }
    }

    public string CartText(Guid customer) => CartRows.TryGetValue(customer, out var cart) ? Text(cart.Items.Select(i => (i.VariantId, i.Quantity))) : "no cart";

    public static string Text(IEnumerable<(Guid Variant, int Quantity)> lines) => string.Join(", ", lines.OrderBy(l => l.Variant).Select(l => $"{l.Variant}×{l.Quantity}"));

    public Task<Result<Guid>> CreateAsync(Guid? customer = null, Guid? campaign = null, string? ip = null) =>
        Create.HandleAsync(new(customer ?? Organiser, Guid.CreateVersion7(), ip, campaign ?? Campaign.Id), Ct);

    /// <summary>A group of <paramref name="customer"/> with one line of a new product. Steps and events so far are forgotten.</summary>
    public async Task<GroupOrder> OpenGroupAsync(Guid? customer = null, Campaign? campaign = null)
    {
        FillCart(customer ?? Organiser, (Product(), 1));
        var id = (await CreateAsync(customer, campaign?.Id)).Value;
        Forget();
        return Rows.Single(g => g.Id == id);
    }

    public Task<Result<Guid>> JoinAsync(GroupOrder group, Guid customer, string? ip = null) => Join.HandleAsync(new(customer, Guid.CreateVersion7(), ip, group.InviteCode), Ct);

    public async Task<GroupOrderMember> JoinOkAsync(GroupOrder group, Guid customer)
    {
        (await JoinAsync(group, customer)).Value.ShouldBe(group.Id);
        Forget();
        return group.ActiveMember(customer)!;
    }

    public Task<Result> SetAsync(GroupOrder group, Guid customer, Guid variant, int quantity) => SetItem.HandleAsync(new(customer, group.Id, variant, quantity), Ct);

    public async Task SetOkAsync(GroupOrder group, Guid customer, Guid variant, int quantity)
    {
        var result = await SetAsync(group, customer, variant, quantity);
        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.Code : null);
        Forget();
    }

    public void Forget()
    {
        Steps.Clear();
        Events.Clear();
    }

    /// <summary>Whether the last command was refused with this code and stored nothing.</summary>
    public void ShouldBeRefused(Result result, string code, Guid? groupId = null)
    {
        result.IsFailure.ShouldBeTrue($"expected {code}");
        result.Error.Code.ShouldBe(code);
        (result.Error.Extensions?.GetValueOrDefault("groupOrderId") as Guid?).ShouldBe(groupId);
        Steps.ShouldNotContain("commit");
    }

    /// <summary><c>MemberLeft of Sara {"lines":2}</c>.</summary>
    public string[] EventTexts() => [.. Events.Select(e => $"{e.Type} of {Name(e.CustomerId)} {JsonDocument.Parse(e.Data).RootElement.GetRawText()}")];

    private string Name(Guid? customer) => customer == Organiser ? "Organiser" : customer == Sara ? "Sara" : customer == Omar ? "Omar" : "?";

    private sealed class Groups(GroupTestWorld world) : IGroupOrderRepository
    {
        public void Add(GroupOrder group) => world.Rows.Add(group);

        public Task<GroupOrder?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken)
        {
            world.Steps.Add("lock group");
            return Task.FromResult(world.Rows.FirstOrDefault(g => g.Id == id));
        }

        public Task<Guid?> FindIdByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken)
        {
            world.Steps.Add("find code");
            return Task.FromResult(world.Rows.FirstOrDefault(g => g.InviteCode == inviteCode)?.Id);
        }

        public Task<IReadOnlyList<OpenMembership>> GetOpenMembershipsAsync(Guid campaignId, Guid customerId, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<OpenMembership>>(
            [
                .. world.Rows
                    .Where(g => g.CampaignId == campaignId && g.StatusAt(now) == GroupOrderStatus.Open)
                    .Select(g => (g.Id, Member: g.ActiveMember(customerId)))
                    .Where(g => g.Member is not null)
                    .Select(g => new OpenMembership(g.Id, g.Member!.Role)),
            ]);

        public Task<Guid?> FindOverdueOwnGroupAsync(Guid campaignId, Guid organiserId, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult(world.Rows
                .SingleOrDefault(g => g.CampaignId == campaignId && g.OrganiserId == organiserId && g.Status == GroupOrderStatus.Open && g.ExpiresAt <= now)?.Id);

        public Task<bool> OrganisesOpenGroupAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult(world.Rows.Any(g => g.OrganiserId == customerId && g.StatusAt(now) == GroupOrderStatus.Open));
    }

    private sealed class Carts(GroupTestWorld world) : ICartRepository
    {
        public Task CreateIfMissingAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
        {
            world.CartRows.TryAdd(customerId, CustomerCart.Create(customerId, now));
            return Task.CompletedTask;
        }

        public Task<CustomerCart?> GetForUpdateAsync(Guid customerId, CancellationToken cancellationToken)
        {
            world.Steps.Add("lock cart");
            return Task.FromResult(world.CartRows.GetValueOrDefault(customerId));
        }

        public Task<IReadOnlyList<CartLineRow>> GetItemsAsync(Guid customerId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
