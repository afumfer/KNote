using System.ComponentModel.DataAnnotations;
using KNote.Model;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Core;

/// <summary>
/// Edit model of the Options dialog: the few settings it shows, flattened, gathered from AppUserSettings
/// and AppUserState. The dialog edits this copy and only <see cref="ApplyTo"/> writes it back, so
/// cancelling leaves the real configuration untouched.
/// </summary>
public class OptionsModel : SmartModelDtoBase
{
    private bool _alarmActivated;
    public bool AlarmActivated
    {
        get { return _alarmActivated; }
        set
        {
            if (_alarmActivated != value)
            {
                _alarmActivated = value;
                OnPropertyChanged("AlarmActivated");
            }
        }
    }

    private int _alarmSeconds;
    public int AlarmSeconds
    {
        get { return _alarmSeconds; }
        set
        {
            if (_alarmSeconds != value)
            {
                _alarmSeconds = value;
                OnPropertyChanged("AlarmSeconds");
            }
        }
    }

    private bool _autoSaveActivated;
    public bool AutoSaveActivated
    {
        get { return _autoSaveActivated; }
        set
        {
            if (_autoSaveActivated != value)
            {
                _autoSaveActivated = value;
                OnPropertyChanged("AutoSaveActivated");
            }
        }
    }

    private int _autoSaveSeconds;
    public int AutoSaveSeconds
    {
        get { return _autoSaveSeconds; }
        set
        {
            if (_autoSaveSeconds != value)
            {
                _autoSaveSeconds = value;
                OnPropertyChanged("AutoSaveSeconds");
            }
        }
    }

    // Applied on the next start (KntLanguages.Apply, in Program): a code of KntLanguages, or empty for the system's.
    private string _uiLanguage = "";
    public string UiLanguage
    {
        get { return _uiLanguage; }
        set
        {
            if (_uiLanguage != value)
            {
                _uiLanguage = value;
                OnPropertyChanged("UiLanguage");
            }
        }
    }

    // Applied on the next start (see AppTheme).
    private AppColorMode _colorMode;
    public AppColorMode ColorMode
    {
        get { return _colorMode; }
        set
        {
            if (_colorMode != value)
            {
                _colorMode = value;
                OnPropertyChanged("ColorMode");
            }
        }
    }

    // Applied on the next start (see Store.Security).
    private AppAuthenticationMode _authenticationMode;
    public AppAuthenticationMode AuthenticationMode
    {
        get { return _authenticationMode; }
        set
        {
            if (_authenticationMode != value)
            {
                _authenticationMode = value;
                OnPropertyChanged("AuthenticationMode");
            }
        }
    }

    private string _chatHubUrl;
    public string ChatHubUrl
    {
        get { return _chatHubUrl; }
        set
        {
            if (_chatHubUrl != value)
            {
                _chatHubUrl = value;
                OnPropertyChanged("ChatHubUrl");
            }
        }
    }

    // The user signed in to the chat room's Server, and the repositories where it signed in, with the token of each
    // one (see ChatHubConfig). Set by signing in from the dialog (the password is not kept), cleared by signing out.
    // The repository connected is chosen in the chat room's window (ChatHubConfig.RepositoryId), not here.
    private string _chatHubUserName;
    public string ChatHubUserName
    {
        get { return _chatHubUserName; }
        set
        {
            if (_chatHubUserName != value)
            {
                _chatHubUserName = value;
                OnPropertyChanged("ChatHubUserName");
            }
        }
    }

    // Replaced as a whole (a new list) when it changes.
    private List<ChatHubRepositoryConfig> _chatHubRepositories = new();
    public List<ChatHubRepositoryConfig> ChatHubRepositories
    {
        get { return _chatHubRepositories; }
        set
        {
            if (_chatHubRepositories != value)
            {
                _chatHubRepositories = value ?? new();
                OnPropertyChanged("ChatHubRepositories");
            }
        }
    }

    public bool ChatHubSignedIn => ChatHubRepositories.Count > 0;

    // Lives in the application state (set automatically when a connection fails); the dialog can clear
    // it after signing in again.
    private bool _chatHubAutoConnectDisabled;
    public bool ChatHubAutoConnectDisabled
    {
        get { return _chatHubAutoConnectDisabled; }
        set
        {
            if (_chatHubAutoConnectDisabled != value)
            {
                _chatHubAutoConnectDisabled = value;
                OnPropertyChanged("ChatHubAutoConnectDisabled");
            }
        }
    }

    private string _smtpHost;
    public string SmtpHost
    {
        get { return _smtpHost; }
        set
        {
            if (_smtpHost != value)
            {
                _smtpHost = value;
                OnPropertyChanged("SmtpHost");
            }
        }
    }

    private int _smtpPort = 587;
    public int SmtpPort
    {
        get { return _smtpPort; }
        set
        {
            if (_smtpPort != value)
            {
                _smtpPort = value;
                OnPropertyChanged("SmtpPort");
            }
        }
    }

    private bool _smtpEnableSsl = true;
    public bool SmtpEnableSsl
    {
        get { return _smtpEnableSsl; }
        set
        {
            if (_smtpEnableSsl != value)
            {
                _smtpEnableSsl = value;
                OnPropertyChanged("SmtpEnableSsl");
            }
        }
    }

    private string _smtpFromAddress;
    public string SmtpFromAddress
    {
        get { return _smtpFromAddress; }
        set
        {
            if (_smtpFromAddress != value)
            {
                _smtpFromAddress = value;
                OnPropertyChanged("SmtpFromAddress");
            }
        }
    }

    private string _smtpFromDisplayName;
    public string SmtpFromDisplayName
    {
        get { return _smtpFromDisplayName; }
        set
        {
            if (_smtpFromDisplayName != value)
            {
                _smtpFromDisplayName = value;
                OnPropertyChanged("SmtpFromDisplayName");
            }
        }
    }

    private string _smtpUsername;
    public string SmtpUsername
    {
        get { return _smtpUsername; }
        set
        {
            if (_smtpUsername != value)
            {
                _smtpUsername = value;
                OnPropertyChanged("SmtpUsername");
            }
        }
    }

    private string _smtpPassword;
    public string SmtpPassword
    {
        get { return _smtpPassword; }
        set
        {
            if (_smtpPassword != value)
            {
                _smtpPassword = value;
                OnPropertyChanged("SmtpPassword");
            }
        }
    }

    // Off where the KNote Server sends the Email alarms (see NotificationsConfig.ProcessEmailAlarms).
    private bool _processEmailAlarms = true;
    public bool ProcessEmailAlarms
    {
        get { return _processEmailAlarms; }
        set
        {
            if (_processEmailAlarms != value)
            {
                _processEmailAlarms = value;
                OnPropertyChanged("ProcessEmailAlarms");
            }
        }
    }

    // «Background work on this computer» (GeneralConfig.BackgroundWork, T36).
    private bool _backgroundWork;
    public bool BackgroundWork
    {
        get { return _backgroundWork; }
        set
        {
            if (_backgroundWork != value)
            {
                _backgroundWork = value;
                OnPropertyChanged("BackgroundWork");
            }
        }
    }

    // Where the catalog is (RepositoriesConfig.Assistant). Not the RepositoryRef itself, which would be taken for a child of this
    // model: its own changes would be this model's.
    private CatalogRepositoryOption _catalogRepository = new(null);
    public CatalogRepositoryOption CatalogRepository
    {
        get { return _catalogRepository; }
        set
        {
            if (!ReferenceEquals(_catalogRepository.Repository, value.Repository))
            {
                _catalogRepository = value;
                OnPropertyChanged("CatalogRepository");
            }
        }
    }

    public static OptionsModel From(AppUserSettings settings, AppUserState state)
    {
        var email = settings.Notifications.Email;

        var model = new OptionsModel
        {
            AlarmActivated = settings.General.AlarmActivated,
            AlarmSeconds = settings.General.AlarmSeconds,
            AutoSaveActivated = settings.General.AutoSaveActivated,
            AutoSaveSeconds = settings.General.AutoSaveSeconds,
            ColorMode = settings.General.ColorMode,
            UiLanguage = settings.General.UiLanguage ?? "",
            BackgroundWork = settings.General.BackgroundWork,
            AuthenticationMode = settings.Security.AuthenticationMode,
            ChatHubUrl = settings.Connectivity.ChatHub.Url,
            ChatHubUserName = settings.Connectivity.ChatHub.UserName,
            ChatHubRepositories = CopyOf(settings.Connectivity.ChatHub.Repositories),
            ChatHubAutoConnectDisabled = state.Session.ChatHubAutoConnectDisabled,
            SmtpHost = email.Host,
            SmtpPort = email.Port,
            SmtpEnableSsl = email.EnableSsl,
            SmtpFromAddress = email.FromAddress,
            SmtpFromDisplayName = email.FromDisplayName,
            SmtpUsername = email.Username,
            SmtpPassword = email.Password,
            ProcessEmailAlarms = settings.Notifications.ProcessEmailAlarms,
            CatalogRepository = CatalogRepositoryOption.Of(settings)
        };
        model.SetIsDirty(false);
        return model;
    }

    public void ApplyTo(AppUserSettings settings, AppUserState state)
    {
        var email = settings.Notifications.Email;

        settings.General.AlarmActivated = AlarmActivated;
        settings.General.AlarmSeconds = AlarmSeconds;
        settings.General.AutoSaveActivated = AutoSaveActivated;
        settings.General.AutoSaveSeconds = AutoSaveSeconds;
        settings.General.ColorMode = ColorMode;
        settings.General.UiLanguage = UiLanguage ?? "";
        settings.General.BackgroundWork = BackgroundWork;
        settings.Security.AuthenticationMode = AuthenticationMode;
        settings.Connectivity.ChatHub.Url = ChatHubUrl;
        settings.Connectivity.ChatHub.UserName = ChatHubUserName;
        settings.Connectivity.ChatHub.Repositories = CopyOf(ChatHubRepositories);
        state.Session.ChatHubAutoConnectDisabled = ChatHubAutoConnectDisabled;
        email.Host = SmtpHost;
        email.Port = SmtpPort;
        email.EnableSsl = SmtpEnableSsl;
        email.FromAddress = SmtpFromAddress;
        email.FromDisplayName = SmtpFromDisplayName;
        email.Username = SmtpUsername;
        email.Password = SmtpPassword;
        settings.Notifications.ProcessEmailAlarms = ProcessEmailAlarms;
        settings.Repositories.Assistant = CatalogRepository.Repository ?? new RepositoryRef();
    }

    // The model and the settings never share the entries (editing one doesn't change the other).
    private static List<ChatHubRepositoryConfig> CopyOf(List<ChatHubRepositoryConfig> repositories) =>
        (repositories ?? new()).Select(r => new ChatHubRepositoryConfig { RepositoryId = r.RepositoryId, Name = r.Name, Token = r.Token }).ToList();

    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var results = new List<ValidationResult>();

        if (AlarmSeconds < 30 || AlarmSeconds > 300)
        {
            results.Add(new ValidationResult
                (WinTexts.OptionsModel_TheAlarmSecondsMustBeIn
                , new[] { "AlarmSeconds" }));
        }

        if (AutoSaveSeconds < 60 || AutoSaveSeconds > 600)
        {
            results.Add(new ValidationResult
                (WinTexts.OptionsModel_TheAutoSaveSecondsMustBe
                , new[] { "AutoSaveSeconds" }));
        }

        return results;
    }
}
