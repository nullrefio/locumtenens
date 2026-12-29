using Microsoft.Extensions.Logging;
using Nullref.Common.ModelBases.Exceptions;

namespace Nullref.LocumTenens.DataStorage.Services.Core;

public interface IServiceConfiguration
{
    DataContext Context { get; }
    ILoggerFactory LoggerFactory { get; }
    IUserContextService UserContextService { get; }
    ICacheProvider LocalCache { get; }
    IDateService DateService { get; }
    IDisciplineResolver DisciplineResolver { get; }
    ISpecialtyResolver SpecialtyResolver { get; }
    IStateResolver StateResolver { get; }
    IRegionResolver RegionResolver { get; }
    IJobTypeResolver JobTypeResolver { get; }
}

[ScopedLifetime]
public class ServiceConfiguration : IServiceConfiguration
{
    internal readonly DataContext _context;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IUserContextService _userContextService;
    private readonly ICacheProvider _localCache;
    private readonly IDateService _dateService;
    private readonly IDisciplineResolver _disciplineResolver;
    private readonly ISpecialtyResolver _specialtyResolver;
    private readonly IStateResolver _stateResolver;
    private readonly IRegionResolver _regionResolver;
    private readonly IJobTypeResolver _jobTypeResolver;

    public ServiceConfiguration(
        DataContext context,
        ILoggerFactory loggerFactory,
        IUserContextService userContextService,
        ICacheProvider localCache,
        IDateService dateService,
        IDisciplineResolver disciplineResolver,
        ISpecialtyResolver specialtyResolver,
        IStateResolver stateResolver,
        IRegionResolver regionResolver,
        IJobTypeResolver jobTypeResolver)
    {
        _context = context;
        _loggerFactory = loggerFactory;
        _userContextService = userContextService;
        _localCache = localCache;
        _dateService = dateService;
        _disciplineResolver = disciplineResolver;
        _specialtyResolver = specialtyResolver;
        _stateResolver = stateResolver;
        _regionResolver = regionResolver;
        _jobTypeResolver = jobTypeResolver;
    }

    public DataContext Context => _context;
    public IUserContextService UserContextService => _userContextService;

    public ICacheProvider LocalCache => _localCache;
    public IDateService DateService => _dateService;
    public IDisciplineResolver DisciplineResolver => _disciplineResolver;
    public ISpecialtyResolver SpecialtyResolver => _specialtyResolver;
    public IStateResolver StateResolver => _stateResolver;
    public IRegionResolver RegionResolver => _regionResolver;
    public IJobTypeResolver JobTypeResolver => _jobTypeResolver;
    public ILoggerFactory LoggerFactory => _loggerFactory;
}

/// <summary>
/// The base every feature service derives from.
/// </summary>
/// <remarks>
/// The calling account is <c>_userContextService.UserId</c> — a <see cref="Guid"/> that is either
/// a <c>Clinician.Id</c> or a <c>FacilityUser.Id</c>, the only two login-able types.
/// <c>UserContextMiddleware</c> puts it there once per request from the validated bearer token,
/// which is why a service can trust it without the controller passing anything. Never take the
/// caller as a method argument: a caller id that travels as a parameter is a caller id that a
/// future call site can get wrong, and every authorization check in this layer depends on it
/// being right. An anonymous request leaves it at <see cref="Guid.Empty"/>, which matches no
/// account row — the routes that need a caller are gated by <c>[Authorize]</c>.
/// </remarks>
public abstract class ServiceBase : DatabaseService
{
    protected readonly IServiceConfiguration _serviceConfiguration;
    protected ICacheProvider _localCache => _serviceConfiguration.LocalCache;

    /// <summary>
    /// The clock. Services read the current time from here, never from <c>DateTime.UtcNow</c>
    /// (standards.md §12), so a test can pin it.
    /// </summary>
    protected IDateService _dateService => _serviceConfiguration.DateService;

    protected ServiceBase(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration.Context, serviceConfiguration.LoggerFactory, serviceConfiguration.UserContextService)
    {
        _serviceConfiguration = serviceConfiguration.ThrowIfArgumentNull();
    }
}

public abstract class DatabaseService : LoggerContainer
{
    protected readonly IUserContextService _userContextService;
    protected readonly DataContext _context;
    private readonly DisposableCollector _collector = new();

    protected DatabaseService(DataContext context, ILoggerFactory loggerFactory, IUserContextService userContextService)
        : base(loggerFactory)
    {
        _context = context.ThrowIfArgumentNull();
        _userContextService = userContextService.ThrowIfArgumentNull();
        _collector.Add(_logger.WithScope(new
        {
            userContextService.ScopeId,
            userContextService.TrackingId,
        }));
    }

    public IUserContextService UserContextService => _userContextService;

    /// <summary>
    /// The caller's seat, required to be an <b>active site admin</b> - the gate on everything in the
    /// Admin section. Anyone else (a clinician's id matches no seat, a facility Admin who is not a
    /// site admin, a deactivated site admin) is a 403.
    /// </summary>
    /// <remarks>
    /// Checked against the database on every call rather than carried as a token claim, so taking the
    /// flag away or deactivating the seat shuts the Admin section immediately instead of when the
    /// bearer token expires.
    /// </remarks>
    protected async Task<DbEntity.FacilityUser> GetCallerSiteAdmin()
    {
        var seat = await _context.FacilityUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId);

        if (seat is null || !seat.IsActive || !seat.IsSiteAdmin)
            throw new ForbiddenException();

        return seat;
    }

    protected override void Dispose(bool disposing)
    {
        (_collector as IDisposable).Dispose();
        base.Dispose(disposing);
    }
}

/// <remarks>
/// Deliberately <b>not</b> <c>[ScopedLifetime]</c>. The API registers it by hand, once, and
/// forwards <c>IUserContextService</c> to that same instance (standards.md §13). An attribute here
/// made <c>InstallServicesAllAssemblies</c> register it a second time, so the middleware wrote the
/// caller onto one object and every service read an empty id off another.
/// </remarks>
public class UserContextModel : BaseUserContextService
{
    public override bool HasUserValue => UserId != Guid.Empty;
}

public class ConfigHelper
{
    public static string SiteName => "LocumTenens";
    public static string SiteUrl => "https://www.locumtenens.cc";
    public static string SiteUrlDisplay => "locumtenens.cc";
    public static string SitePhone => "800-555-1212";
    public static string SupportEmail => "support@locumtenens.example";
}
