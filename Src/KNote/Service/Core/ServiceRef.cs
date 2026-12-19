using System;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Repository;
using Microsoft.Extensions.Logging;

namespace KNote.Service.Core;

public class ServiceRef
{
    #region Properties 

    public Guid IdServiceRef
    {
        get
        {
            return Service.IdServiceRef;
        }
    }

    // Not to be confused with IdServiceRef, which identifies this ServiceRef while the application runs:
    // RepositoryId identifies the database itself and never changes (see LoadRepositoryInfo).
    public Guid RepositoryId
    {
        get
        {
            return RepositoryRef?.RepositoryId ?? Guid.Empty;
        }
    }

    public string Name
    {
        get
        {
            return RepositoryRef?.Name;
        }
    }

    public RepositoryRef RepositoryRef { get; protected set; }

    private IKntRepository _repository;
    protected IKntRepository Repository
    {
        get
        {
            _repository ??= KntRepositoryFactory.Create(RepositoryRef);
            return _repository;
        }

    }

    public IKntService _service;
    public IKntService Service
    {
        get
        {
            if (_service == null)
            {
                _service = new KntService(Repository, ActivateMessageBroker);
                _service.UserIdentityName = UserIdentityName;
                _service.EnforceAuthorization = EnforceAuthorization;
                // The changes made in the desktop app, for the history (H11).
                _service.HistoryOrigin = EnumHistoryOrigin.Desktop;
            }
            return _service;
        }
    }

    public string UserIdentityName { get; init; }

    public bool ActivateMessageBroker { get; init; }

    // ServiceRef is ClientWin's way into the Service layer (Server builds KntService through DI instead),
    // so by default every command is checked against the role of UserIdentityName in this repository.
    public bool EnforceAuthorization { get; }

    #endregion

    #region Constructor

    /// <param name="createDatabase">A new repository: its database is created if it doesn't exist. Otherwise it has to exist.</param>
    public ServiceRef(RepositoryRef repositoryRef, string userIdentityName, bool activateMessageBroker = false, ILogger logger = null,
        bool enforceAuthorization = true, bool createDatabase = false)
    {
        if (createDatabase)
            KntRepositoryFactory.CreateDatabase(repositoryRef);

        RepositoryRef = repositoryRef;
        UserIdentityName = userIdentityName;
        ActivateMessageBroker = activateMessageBroker;
        EnforceAuthorization = enforceAuthorization;
        // Its name is read from the database here: the measure says the one of its connection (its file or database).
        using (KntTimings.Measure($"Open repository {repositoryRef?.GetDefaultName()} · database, schema and identity"))
        {
            Service.Logger = logger;
            LoadRepositoryInfo();
        }
        // The trash of the history is emptied by the job engine of the host when it sees the repository (HistoryPurgeJob, RunOnOpen,
        // T4), in the background: not here, on the thread that opens it.
    }

    #endregion

    #region Public methods

    // The repository's id and name come from its database (opened, and given them if it had none, by
    // KntRepositoryFactory when Service was built above), not from the configuration. A repository that
    // can't tell them can't be told apart from the others, so it is not opened.
    public void LoadRepositoryInfo()
    {
        var result = Task.Run(() => Service.SystemValues.GetRepositoryInfoAsync()).GetAwaiter().GetResult();
        if (!result.IsValid)
            throw new KntServiceException($"The identity of the repository '{RepositoryRef?.Name}' could not be read: {result.ErrorMessage}");

        RepositoryRef.RepositoryId = result.Entity.RepositoryId;
        RepositoryRef.Name = result.Entity.Name;
        RepositoryRef.CitationMark = result.Entity.CitationMark;
    }

    #endregion 
}
