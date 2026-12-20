using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Serialization;

namespace KNote.Model;

// Root of KNoteData.config since schema version 2: what the USER configures (options, repositories, AI
// providers, e-mail account, connectivity). What the application writes by itself (window positions,
// last active repository, alarm rows...) lives in AppUserState / KNoteState.config, so day-to-day use never
// rewrites this file - which holds the secrets (stored encrypted, see ClientWin.Core.AppUserSettingsSecrets).
// The pre-V2 flat layout (root <AppConfig>) is read through AppConfigV1 and converted by AppConfigMigrator.
[Serializable]
public class AppUserSettings
{
    public const int CurrentSchemaVersion = 2;

    [XmlAttribute("schemaVersion")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public GeneralConfig General { get; set; } = new();

    public SecurityConfig Security { get; set; } = new();

    public RepositoriesConfig Repositories { get; set; } = new();

    public AiConfig Ai { get; set; } = new();

    public NotificationsConfig Notifications { get; set; } = new();

    public ConnectivityConfig Connectivity { get; set; } = new();
}

[Serializable]
public class GeneralConfig
{
    public bool LogActivated { get; set; }

    public string LogFile { get; set; }

    public bool AlarmActivated { get; set; }

    public int AlarmSeconds { get; set; }

    public bool AutoSaveActivated { get; set; }

    public int AutoSaveSeconds { get; set; }

    // Color mode of the desktop app (ClientWin). Applied once, at startup: changing it takes a restart.
    public AppColorMode ColorMode { get; set; } = AppColorMode.Light;

    // Language of the interface of the desktop app (a code of KntLanguages); empty, the system's. Applied once, at startup.
    public string UiLanguage { get; set; } = "";

    // «Background work on this computer» (KNote's background jobs, T1, T36): the automatic work of KNote Atlas with the AI runs in this
    // app. Off by default (a desktop app is closed and opened, and its user works with the model); the Server keeps it on.
    public bool BackgroundWork { get; set; }
}

public enum AppColorMode
{
    Light,
    Dark,
    // Follows the Windows "app mode" setting (light or dark) at startup.
    System
}

[Serializable]
public class SecurityConfig
{
    // How the desktop app (ClientWin) identifies its user. Applied once, at startup: changing it takes a
    // restart. Windows by default, also on the first run.
    public AppAuthenticationMode AuthenticationMode { get; set; } = AppAuthenticationMode.Windows;
}

public enum AppAuthenticationMode
{
    // The Windows account running the application, trusted as is (like SQL Server's integrated security).
    Windows,
    // A KNote user name and password, asked for at startup and checked against every repository's Users.
    Credentials
}

[Serializable]
public class RepositoriesConfig
{
    public List<RepositoryRef> Items { get; set; } = new();

    // Same semantic as the old AssistantRepositoryRef: never null, and "not configured" means a
    // ConnectionString of null.
    public RepositoryRef Assistant { get; set; } = new();
}

[Serializable]
public class AiConfig
{
    // Configured AI providers (provider, model, API key, host for Ollama) consumed by KNoteAIAssistantCtrl.
    public List<AiProviderRef> Providers { get; set; } = new();
}

[Serializable]
public class NotificationsConfig
{
    public EmailConfig Email { get; set; } = new();

    // Whether this app sends the Email alarms of its user (with Email). Off where the KNote Server sends them (its job EmailAlarms,
    // turned on in each repository): each alarm is sent once by whoever checks first, so either one may send it otherwise.
    public bool ProcessEmailAlarms { get; set; } = true;
}

// SMTP account used to send Email-type alarm notifications (one account per installation). The password
// is encrypted on disk. Username is optional: when empty, FromAddress is used as the SMTP auth username.
[Serializable]
public class EmailConfig
{
    public string Host { get; set; }

    public int Port { get; set; } = 587;

    public bool EnableSsl { get; set; } = true;

    public string FromAddress { get; set; }

    public string FromDisplayName { get; set; }

    public string Username { get; set; }

    public string Password { get; set; }
}

[Serializable]
public class ConnectivityConfig
{
    public ChatHubConfig ChatHub { get; set; } = new();

    public MessageBrokerConfig MessageBroker { get; set; } = new();

    // RS-232 settings of the KntServerCOM component.
    public ServerCOMConfig ServerCOM { get; set; } = new();
}

// The chat room of a KNote Server (its hub, ChatRoomHubContract). The user signs in to that Server once, from Options:
// only the user name and the token the Server gives (a JWT, valid for a year) are kept, the token encrypted on disk
// (see AppUserSettingsSecrets in ClientWin); the password is not kept. The token belongs to the Server of Url.
[Serializable]
public class ChatHubConfig
{
    public string Url { get; set; }

    public string UserName { get; set; }

    // The repositories of the Server where the user signed in (each one has its chat room), with a token for each
    // one, obtained when signing in once from Options. The chat room connected is the one of RepositoryId.
    public List<ChatHubRepositoryConfig> Repositories { get; set; } = new();

    public Guid? RepositoryId { get; set; }

    // The repository connected: the one chosen or, if it is no longer among them, the first one. Null if not signed in.
    public ChatHubRepositoryConfig Current() =>
        Repositories.FirstOrDefault(r => r.RepositoryId == RepositoryId) ?? Repositories.FirstOrDefault();

    // The token of the repository connected (Current), null if not signed in.
    [XmlIgnore]
    public string Token => Current()?.Token;
}

// A repository of the chat room's Server and the token of the user's sign in there (encrypted on disk).
[Serializable]
public class ChatHubRepositoryConfig
{
    public Guid RepositoryId { get; set; }

    public string Name { get; set; }

    public string Token { get; set; }
}

[Serializable]
public class MessageBrokerConfig
{
    public bool Activated { get; set; }
}
