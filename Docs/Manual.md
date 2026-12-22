# KNote manual

## Introduction 

KNote is a minimalist note and task manager. Tasks or notes are stored in databases and can be organized in thematic folders. These notes can contain different resources (images, attachments, ...), link various alarms and be enriched with custom attributes. KNote also integrates a minimalist language with which you can automate tasks. In addition to the task manager, you can give KNote other uses, for example a small content manager.

Two different database engines are supported, Sqlite for personal tasks and SQL server for corporate use.

KNote also has two different front-ends, an old-school Windows desktop application (WinForm app) and a Web application (Blazor app). 


## User's Guide 

### Configuration files (desktop app)

The Windows desktop application keeps its configuration in the folder `%LocalAppData%\KNote`, in two XML files:

| File | What it holds | When it changes |
|---|---|---|
| `KNoteData.config` | What you configure: the language of the interface, how you sign in, repositories (their names are kept in their databases, see *Repositories*), AI providers, e-mail (SMTP) account, alarm and auto-save options, chat room (its server and your sign-in token) and ServerCOM settings. | Only when you change a setting. |
| `KNoteState.config` | What KNote remembers by itself: last user name you signed in with (never the password), last active folder, window positions and sizes, list layout, visible panels, the rows of the alarms panel, and the last AI provider and view options of the AI assistant. | As you use the application. |

Deleting `KNoteState.config` only resets the window layout. Deleting `KNoteData.config` makes KNote start as if it were the first run: your databases are not deleted, but the list of repositories and AI providers is lost.

**Passwords and API keys.** The e-mail account password, the API keys of the AI providers (also the web search key of Ollama), the sign-in token of the chat room and the password inside a repository connection string (SQL authentication) are stored encrypted with Windows data protection, tied to your Windows user and this computer. Connection strings without a password (SQLite, Windows authentication) stay readable. If you copy `KNoteData.config` to another computer or user, those secrets cannot be decrypted: KNote tells you at startup which ones must be entered again, and everything else loads normally. A secret typed in plain text into the file by hand is accepted and gets encrypted the next time the file is saved.

**Backups.** Every time a file is saved, the previous version is kept next to it as `KNoteData.config.bak` / `KNoteState.config.bak`. If a file cannot be read, KNote loads its `.bak` and tells you.

**Upgrading from a previous version.** Older versions kept everything in a single `KNoteData.config`. The first time this version starts, it converts that file automatically into the two files above, keeping all your values (passwords and API keys are kept, now encrypted). A copy of the old file, **without** passwords and API keys, is kept as `KNoteData.config.v1.bak`.

**Going back to an older version.** Older versions cannot read the new files and will fail at startup. To go back: close KNote, keep a copy of the current `KNoteData.config` somewhere else, rename `KNoteData.config.v1.bak` to `KNoteData.config`, delete `KNoteState.config`, start the older version and enter your passwords and API keys again.

### Language of the interface

KNote shows its menus, windows and messages in Chinese (simplified and traditional), Czech, English, French, German, Italian, Japanese, Korean, Polish, Portuguese (Brazil), Russian, Spanish and Turkish. By default it uses the language of the system (in the web app, the browser's); if KNote doesn't have it, another variant of the same language (Portuguese of Portugal shows the Brazilian one), or else English. Only the language changes: dates, numbers and the separator of the CSV files keep following the regional settings of Windows or of the browser.

- **Desktop app**: **Tools > Options ...**, tab **Global options**, **Language**. *System language* follows Windows. KNote offers to restart to apply it. It is saved in `KNoteData.config`.
- **Web app**: the **Appearance** panel (the palette button of the top bar), **Language**. *System language* follows the browser. The app starts again in the language chosen. The browser remembers it (in a cookie), so each browser keeps its own; the server also writes in it the messages and reports it makes for you.
- **The launcher of KNote Local** follows the language of Windows.

What KNote sends to the AI and gets from it is in English, as are the logs. The texts KNote writes in the notes (summaries, extractions, knowledge cards) keep the language they were written in. The translations other than English and Spanish were made by machine and may have mistakes.

### Signing in, users and roles (desktop app)

**How you sign in.** By default the desktop app identifies you with your **Windows account**, without asking for anything (like the integrated security of SQL Server). In **Options → Sign in** you can choose **With a KNote user name and password** instead; the change applies the next time KNote starts (it offers to restart). From then on, KNote asks for a user name and password at startup, proposing the last user name used. The sign-in window also has a **Use my Windows account instead** link, which signs in with the Windows account and switches the option back.

**Each repository has its own users.** When KNote starts, and whenever you link or create a repository, it checks your user in that repository:

| Situation | What happens |
|---|---|
| You are registered there | The repository is linked. With a KNote user name, the password must also match. |
| You are not registered there | The **Register user** window asks for your full name and e-mail (and a password). If you sign in with a KNote user name, the password is the one you signed in with, so the same credentials open all your repositories. |
| Wrong password, user disabled, or registration cancelled | The repository is not available in this session. It stays in your configuration and is tried again at the next start; KNote tells you why once the main window opens. |

If none of your repositories accepts you, KNote lets you try again (signing in again with a KNote user name) or close.

**Roles.** Your role is per repository, so you can be an Admin of your personal repository and a Guest in a shared one. The roles are hierarchical: each one can do everything the previous ones can, and more.

| Role | What it adds |
|---|---|
| **Guest** | Browse folders and notes, search and filter, open notes to read them, link and unlink repositories, help and about. |
| **Staff** | Create, edit and delete notes (and their tasks, resources, alarms and trace notes), PostIts, move notes and change tags, print and export to CSV, application info alarms, options, AI providers, chat and AI assistant. |
| **Project manager** | Create, edit and delete folders, KntScript console and running the code of notes, KNote assistants of the catalog. |
| **Admin** | Manage the repository (users, note types, attributes, trace note types), create repositories, COM port server and lab tools. |

The options that don't belong to one repository (options, AI, chat, scripts, creating a repository...) use your highest role among your repositories.

**Who gets which role.** The first user who registers in a repository where `adminKNote` is still the only Admin becomes an Admin too: the creator of a new repository manages it. From then on, new users register as **Guest** until an Admin raises their role in **Repository → Users**.

**Where to see it.** The status bar of the management window shows your user, your role in the active repository (it changes as you move to a folder of another repository) and your application role, e.g. `jdoe · Personal repository: Admin · Application: Admin`. Its tooltip, above the status bar, shows how you signed in and your role in every linked repository; a double click opens **My profile**.

**Your profile and password.** **Tools → User** has two options, for any role:

- **My profile ...**: your full name and e-mail, as they are in the active repository. Only an Admin can change your user name. Changing the e-mail asks for your current password. **Save it in every linked repository** (checked by default; shown when there is more than one) saves them in all your repositories.
- **Change password ...**: your current password and the new one, twice. It changes in every linked repository, as each one keeps your user (signed in with a KNote user name, the same password must open all of them). If a repository refuses it (another password there, a disabled user...), the others change anyway and KNote tells you which; signed in with a KNote user name, that repository won't open in your next session until it has the same password.

A new password has at least 8 characters and can't be your user name, also when you register or an Admin sets it; the passwords set before keep working.

**Forgot your password?** The link of the sign-in window explains who can set a new one, as your user is kept in each repository and the desktop app has no e-mail to send a link from: an Admin of each repository (**File → Repositories → Edit repository properties → Users**, edit the user, **Reset password**); the web app's **Forgot your password?**, if the repository is also used by the web app; or your Windows account, if your repositories have that user.

**When an option isn't for your role.** All the menus stay available; choosing one your role doesn't allow just tells you which role it takes. A note opened by a Guest opens to be read: KNote says so, and changes can't be saved. Automatic processes (reopening PostIts, alarms, script alarms) skip the repositories where your role doesn't allow them.

**Upgrading from a previous version.** The first time a database is opened with this version it is updated automatically: the role *Public* is renamed **Guest** (so users registered as *Public* can only read until an Admin raises them to Staff), the typo *ProjecManager* becomes **ProjectManager**, and the demo user `owner` is deleted if it was never used. Older versions don't know the new role names; keep a copy of a shared database before opening it with this version.

These permissions are enforced by the application. Somebody who connects to the database directly, with its connection string, is not restricted by them: protect shared databases with the database's own permissions too.

### Repositories (desktop app)

A repository is a KNote database, SQLite or SQL Server. The **Repository** menu links an existing one, creates a new one or edits the properties of the selected one. Their **General** tab asks, in this order, for the type of database, where it is (directory and file for SQLite; server\instance and database for SQL Server), the resources container (its name, whether to save a copy of each resource in the database, its root folder and its root URL) and the repository's **Name**.

**Default values.** **Create new repository** opens with everything filled in, so giving it a **Name** is enough:

- **SQLite**: the database in `%LocalAppData%\KNote\Data` and the resources in a folder of their own in `%LocalAppData%\KNote\Resources`, both named after the repository (*My work* gives `My_work.db` and `My_work`). They change with the name until you write something else in them, and KNote never proposes a file that already exists or a folder that already has something in it.
- **SQL Server**: the server of another repository you have linked, if there is one, and the database `KNote_` followed by the name. KNote creates the database if it doesn't exist, so your Windows account needs permission to create databases on that server. **Save a copy of the resource content in database** is checked, because the other users of the database may not reach your folder; in SQLite it is unchecked.
- The folders KNote proposes are created when you accept. One you write yourself must already exist.

When you link an existing repository, KNote only proposes the name of the resources container: the rest is where that repository already is.

**The root URL of the resources** is the address the notes use for their images and files. Leave it empty and KNote calculates it from the root folder: `D:\Notes\My resources` gives `file:///D:/Notes/My%20resources`. If you change the folder, the URL changes with it, unless you wrote another one (for example, the address of a web server that publishes the same folder), which is kept as it is.

**The name is kept in the database.** The name you see in the folders tree, the status bar and the window titles is stored in the repository's own database, so everybody who opens it, in the desktop app or in the web app, sees the same name. You give it when you create the repository, and an Admin of the repository can change it in **Edit repository properties**. It can't be the name of another repository you have linked. When you link an existing repository the name isn't asked: it is the one in its database.

**One link per database.** Each database is also given an identifier of its own when it is created. A database that is already linked can't be linked again, nor can a copy of it (copying a database copies its identifier too): KNote tells you which repository it is. If two repositories of your configuration turn out to be the same database, only the first one is opened, and KNote tells you at startup.

**SQLite files.** KNote opens SQLite databases in WAL mode, so that several users of the web app, or several windows, can save at the same time. Next to the database file (e.g. `knote.db`) you will see two more files while it is in use, `knote.db-wal` and `knote.db-shm`: they belong to the database, don't delete them. To copy the database (a backup, another computer), close KNote and the web server first, so that everything is in the `.db` file. Keep SQLite databases on a disk of the computer that uses them, not in a network folder.

**Upgrading from a previous version.** Earlier versions kept the repository's name (its *alias*) in `KNoteData.config`. The first time this version opens a repository, its database takes that alias as its name (or, if there is none, the name of the database: the SQLite file or the SQL Server database), and the alias is removed from the file. A repository that can't be opened keeps its alias until it can. If another user already opened a shared database with this version, you see the name that user's alias gave it; an Admin can rename it.

**System types.** The note types, and the types of relation between notes, whose names start with `@` belong to the system: KNote uses them for its own notes (the conversations with the assistant, the summaries...) and for its catalogs. Nobody can create, change or delete them, nor their attributes, and the name of a type of yours can't start with `@`.

- The lists of types and of attributes only have yours. Check **Show system types** below the list (**Show the attributes of the system types**, for the attributes) to see the ones of the system, with a description of what each one is for. In the desktop app they are in the tabs **Note types**, **Trace note types** and **Attributes** of **Edit repository properties**; in the web app, in the tabs **Notes types**, **Trace note types** and **Attributes management** of the **Admin panel**.
- Five of them are for your own notes: `@Template` (text templates), `@Code` (code snippets and scripts), `@Prompt` (instructions for the assistant) and `@Assistant` (ready-made AI requests), and the type of relation `@IncludeCode` (a script that includes the code of another note). If the repository doesn't have one, choose it in that list and press **Add to this repository** (Admin role). It can't be removed afterwards. KNote creates the others when it needs them.
- Where you choose the type of a note or of a relation, these come after yours. The filters have all of them, with the ones of the system at the end.
- If you already had a type of your own that starts with `@`, it stays in your list with the notice *Reserved name*, and its notes don't change. To change it you have to give it a name without `@`; you can also delete it, if nothing uses it.

**The catalog repository** (advanced). The templates, code snippets, prompts and assistants you choose with the options *... from catalog* and **Insert code snippet ...** are notes of the types `@Template`, `@Code`, `@Prompt` and `@Assistant`. By default KNote looks for them in the repository of the note you are working with. If you keep them all in one repository, choose it in **Options**, tab **Advanced**, **Catalog repository**: KNote takes them from there whatever note you are in.

- The list has your linked repositories: to use another one, link it or create it first. The change applies when you accept the options, without restarting.
- The catalog is only read. To change its notes, open them in the repository itself, as any other note.
- Removing the link of that repository doesn't change the catalog: the list then shows it as *(not linked)*. If it couldn't be opened when KNote started, it is shown as *(not available)* and KNote tries again the next time it starts; meanwhile the repository of each note is used.

### Notes list (desktop app)

**Refreshing the list.** **Edit → Refresh notes list** (`Ctrl+R`) reads the notes of the selected folder, search or filter again from the database and sorts them again. Use it after changing the field the list is ordered by (the priority, for instance): an edited note is updated in the list, but it isn't moved to its new place until the list is refreshed. The selected note stays selected.

**All the notes of a repository.** Clicking a repository's node in the folders tree (the one with its name in brackets) lists all of its notes. As that can take a long time in a large database, KNote asks first: **Cancel** leaves the notes list and the note viewer empty. Refreshing the list you have already loaded doesn't ask again.

**Safe notes.** A note's description can carry HTML (written in the HTML editor or in Markdown). To protect whoever reads it, KNote shows it without what could run code on its own (scripts, `javascript:` links, forms...), both in the desktop app and in the web app; the formatting (fonts, colors, tables, images, links) is kept.

### Diagrams in notes

A note written in Markdown can include diagrams (flowcharts, sequence, class or state diagrams, Gantt charts, pie charts...) described as text with [Mermaid](https://mermaid.js.org/): write the description in a code block whose language is `mermaid`. For example:

````markdown
```mermaid
flowchart LR
    WIN["Desktop app<br/>KNote.ClientWin"] --> DB[("Notes database")]
    WEB["Web app<br/>KNote.Client"] -- "through the server" --> DB
```
````

Both apps draw it wherever the note is shown as it looks: in the desktop app, the note's view, its tasks and the post-it; in the web app, Home, the note view and the **Preview** of the description and of the tasks.

- In a label, `<br/>` starts a new line.
- If the description has an error, the block is shown as text, so you can see it and fix it.
- Diagrams follow the light or dark mode (in the web app they change with the theme). A note with colors of its own, shown on a white sheet in the dark themes of the web app, keeps its diagrams light.
- They are not drawn in the desktop app's HTML editor and Markdown view (they are text there), in prints and PDFs, or in the answers of the AI assistant and the messages of the chat room.
- No Internet connection is needed: Mermaid comes with KNote. A note with diagrams takes a little longer to show (about half a second); the others are not affected.
- They are safe to show: Mermaid draws them with its strict security level and, in the desktop app, the page of a note with diagrams can run only KNote's own scripts (a Content Security Policy).

### Note history

KNote notes who changed what in a repository, when and from where, and keeps the earlier versions of the notes, so you can see how a note was, compare it, bring a version back or recover a deleted note. Both apps share it: it is kept in the repository's database. The history starts the day this version of KNote is installed; nothing before that day is in it.

**What is noted.** The changes of the notes: their own data (topic, text, tags, type, folder and attributes), their tasks, resources, alarms and relations, and their deletion. And the changes of the structure of the repository: folders, note types, attributes and their lists of values, relation types, users and settings. Each line says who made the change, when, from where (**Desktop**, **Web**, **Assistant** for what the AI assistant does, **Script** for KntScript, **Broker** for the message broker, **KNote** for what KNote does by itself) and what changed. The changes of the same user to the same note from the same place within 10 minutes are one line (a *session*): the autosave of the editor doesn't fill the history.

**Versions.** When a change touches the note's own data, KNote keeps how the note was before it: those are its versions. The changes of its tasks, resources, alarms or relations, and the changes of the structure, are noted without a version.

**What is not noted.** What the AI writes in the resources (descriptions and texts of the photos and documents), the order of the resources and of the notes of a folder, the windows of the post-its, the state of a note, the relations KNote creates by itself (the summaries' *Derived from*, the suggestions of *Suggested by KNote* and the ones dismissed) and the notes KNote writes by itself: the AI assistant's conversations, the chat room threads, *Note relevance* and the search evaluation reports. Passwords are never noted (only that one was changed), nor the e-mail of a user or the value of a generic setting (only that they changed).

**The History tab.** The last tab of the note editor, in both apps: its changes, the newest first (**When**, **Who**, **From**, **Change** and **State**), 100 at a time, with **Show more**. A new note has no history until it is saved.

- **See this version** (or a double click): the note as it was after the selected change, read-only. If some copies in between are no longer kept, it says so: that version includes later changes.
- **Compare**: what the selected change did, field by field and the text line by line, with the changed words highlighted (not for a change of its tasks, resources, alarms or relations only, nor for its deletion). **Compare with the current note** compares that version with the note as it is now (the only comparison left when the copy before the change is no longer kept).
- **Restore** (Staff role or higher): brings the note back as it was after the selected change. It asks first and saves your unsaved changes before restoring. Restoring is one more change (**Restored the version of ...**), so it can be undone by restoring the line before it. A folder, a note type or an attribute that no longer exists is left as it is now, and KNote tells you. In the desktop app, **Restore** is only in the note's own editor window.
- **State** says, with the color of the line and a legend under the list, what can be done with each version: nothing (no color) means it can be restored; **Includes later changes** (amber): restoring it brings back a later version, because the copies in between are no longer kept; **The note now** (grey): the version after the last change is the note as it is now, there is nothing to restore; **Can't be restored** (orange): it is a deletion, or no copy after it is kept.

**Discarding the changes not saved** (desktop app): **Undo**, in the toolbar of the note editor, discards everything not saved yet, also the tasks, resources, alarms, relations, attributes, type and folder changed in the editor: it reads the note again as it was last saved (a new note goes back to blank). It changes nothing in the database. With the autosave on, it goes back to the last autosave; the earlier versions are in the **History** tab.

**Recover deleted notes** (Staff role or higher): in the desktop app, **Edit > Recover deleted notes ...** (on the repository selected); in the web app, the **Utils** menu of **Quick search**, **Tree panel** and **Notes filter**. It lists the deleted notes that can still be recovered (30 days after their deletion by default), with who deleted them and when. **See this version** shows a note as it was deleted; **Recover** creates it again: the same note (its history goes on), with its number if it is free (if not, another one, and it tells you), in its folder (or Home, if the folder no longer exists), with its type and the attributes that still exist. Its tasks, resources, alarms and relations don't come back, and it tells you; then it offers to open the note. **Remove permanently** (Admin) removes a note from the deleted notes at once: it can't be undone, and its lines stay in the history with one more, **Removed permanently from the deleted notes**.

**Repository changes** (any user): in the desktop app, **Edit > Repository changes ...**; in the web app, **Utils > Repository changes ...**. The changes of the repository in a period, the newest first, 100 at a time, with **Show more**: when, who, from where, what (the note or the element of the structure) and the change. The filters are the period (the last 7 days at first), **What** (notes, folders, note types...), the action, the user and where it was made from; each change of a filter reads the list again. The changes of the structure are only shown to the Project manager and Admin roles. **Open note** opens a note that exists (also a double click), **See this version** shows a note as it was after any change of it, and **Recover deleted notes ...** (Staff role or higher) opens that window with the note of the deletion chosen already selected. **State** says, with the color of the line and the legend under the list, what can be brought back of each line: nothing (no color) means the note exists; **Recoverable until** a day (amber): the note is in the deleted notes, and a user without the Staff role reads **Recoverable by Staff and up**; **Can't be recovered** (orange): the note was deleted and its copy is no longer kept; **Only noted** (grey): a change of the structure, which has no versions. The runs of the background jobs (**What** = **Background jobs**) are shown to any user, without a state: **Open note** opens the note a job worked on, and with several, **Open note ...** asks which (see *Background jobs*).

**Repository hygiene** (Staff role or higher): in the desktop app, **Tools > Repository hygiene ...** (on the repository selected); in the web app, **Utils > Repository hygiene ...**. A report of what could be tidied up in the repository, without the AI: possible duplicates, short forgotten notes, folders that are empty or have only one note, and lost files (what each one is, in *What to tidy up*, in the AI assistant). The lists are whole. A click on the number of a note opens it. It can be printed or saved as PDF. It changes nothing, and it shows what there was when it was opened: to see your changes, open it again.

**How long the versions are kept** (Admin): in the desktop app, the **History** tab of **Repositories > Edit repository properties ...**; in the web app, the **History** tab of **Admin**. By default: all the versions for 3 months; then the first one of each day until 12 months; then the first one of each month. A note bigger than 2 MB is noted without its version, a note keeps 500 versions at most (the oldest go first) and a deleted note can be recovered for 30 days. Before saving a shorter retention, KNote tells you what it will empty. The retention only empties versions: the lines of the notes and of the structure always stay. **Days of the background jobs log** is how long the lines of the background jobs are kept (90 by default; 0: they are not noted).

**Privacy.** The history is in the repository's database: whoever can open the database can read the versions of the notes, also those of the deleted ones until they leave the deleted notes. To remove a deleted note at once, an Admin uses **Remove permanently**.

### Background jobs

KNote does some work by itself, in the background: it brings the semantic index up to date, processes the pending photos and documents, writes the extended summaries, translations and period summaries you ask for, empties the history (the **History purge**, every day at 03:00 and when a repository is opened) and checks the alarms. In each app it all goes through the same queue: one job of the AI at a time (the index, the resources, the summaries) and, apart from them, one light job at a time (the history purge, the alarms), so the light ones never wait for the AI.

**The Background jobs panel.** In the desktop app, **Tools → Background jobs ...** or the indicator of the status bar; in the web app, the icon at the top. When a job has been running for 2 seconds, the indicator says how many are running (**2 jobs running**). The panel has three tabs:

- **Now**: what runs and what waits, with its progress, who asked for it (**KNote** when KNote started it by itself) and why it waits. **Cancel** stops a job: whoever asked for it can, and an Admin can cancel any.
- **Scheduled**: the jobs that run by themselves in each repository: when (**Every day at 03:00**, **Every 15 minutes**...), who handles it (**Handled by**: when several apps or servers use the same repository, only one of them runs each of these jobs; **Nobody now** if none: the first one that looks takes it; one that stopped without letting go, for example a server stopped by force, keeps its jobs some minutes more, and the state says until when: **The Server keeps this job until 21:07**), its last run and its state. The tab is read again every 30 seconds while you look at it. Below, what the app does by itself in this computer (the autosave and the alarms check of the desktop app) or in this browser (the alarms check of the web app). **Run now** (Project manager role or higher) runs a job at once; **Settings ...** (Admin) turns each job on or off and sets when it runs: every day at a time, or every few minutes (optionally only between two hours), and on which days. In the desktop app, choose the repository at the top (at first, the active one); **Settings ...** are the ones of that repository.
- **Log**: what the jobs of the repository did in the last 7 days, in every app and server that uses it, the newest first, 100 at a time with **Show more**: when, which job (marked if it failed), who asked for it and what happened. The runs of a job on the same day, in the same computer and for the same user, go in one line (how many runs and items, and the last message); a failure has its own line. A run with nothing to do is not noted. The **Alarm notices** lines are the *Application info* alarm notices KNote handed over to each user (in the web app or the desktop app), with their notes. In the desktop app, choose the repository at the top. **Open note** opens the note a job worked on (a summary, a translation, a described photo...); with several, **Open note ...** asks which. **Refresh** reads the log again; it is also read again when a job ends.

The same lines are in **Repository changes** (see *Note history*), with **What** = **Background jobs**, for any user. They are kept for the **Days of the background jobs log** of the history's retention (90 by default; with 0 the jobs are not noted, and the next purge removes the lines already noted).

**Keeping KNote Atlas up to date (Admin).** Three jobs of **Scheduled** keep it up to date by themselves; the first two do what **Update now** and **Process pending resources** do. All three are off by default: an Admin turns them on, and changes when they run, in **Settings ...**.

- **Semantic index maintenance** (every 15 minutes, up to 50 notes per run): brings the pending notes of the semantic index up to date, the very long ones too. A note you save is indexed 5 minutes after your last change, so it is not indexed again and again while you write. While it is on, a search by meaning asks for nothing: it says who brings the pending notes up to date (**The index maintenance (the Server) brings them up to date: search again in a few minutes.**). It needs the repository's embedding model where it runs.
- **Photos and documents** (every 30 minutes between 01:00 and 06:00, up to 20 resources per run): describes the photos, reads the documents, transcribes the scanned pages and writes the short summaries, as **Process pending resources**, and never touches the descriptions written by people. It only uses the repository's **Recommended LLM** (**KNote Atlas → Repository models**): without one, it does not run; if that model doesn't see images, it does only the documents and its line in **Log** says so.
- **Suggested relations** (every 15 minutes, up to 100 notes per run): keeps, for each note, the notes KNote suggests relating to it (see *Suggested by KNote* in *Search by meaning*): the ones it cites (`#123` in its text or its tasks) or that cite it, and its 5 most similar of the semantic index. It does the notes changed since it last went through them (a note you save, about 6 minutes after your last change) and, in each run, 25 more in turn, so the suggestions of the notes nobody changes are kept up to date too. It needs no model and sends nothing: it uses the vectors already in the index (without an index, only the citations). It never touches the relations made by people.

Each of them is done by one app or server only (**Handled by**); one that doesn't have the model doesn't take it, and **Scheduled** says why. In the desktop app they also need **Background work on this computer** (below) and the Staff role or higher in the repository. They make way when a person is using the AI, and a long piece of work is done a part at a time, so what people ask for goes first. **With a paid model, turning them on means accepting that KNote sends its provider, without asking each time, the content of the notes (to the embedding model) and the photos and documents (to the recommended LLM).** **Suggested relations** sends nothing.

**Scheduled summaries** (every 15 minutes, **on** by default) makes the summaries of *Scheduled summaries* (below) when their time comes: one per run, with the repository's **Recommended LLM** (without one, it does not run). Without schedules it does nothing. In the desktop app it also needs **Background work on this computer** and the Staff role or higher; it emails with the account of **Options → Email**, and the server with its own (**Email** section; in KNote Local, **Admin panel → This computer → Email**).

**Knowledge base** (every 30 minutes between 01:00 and 06:00, up to 3 cards per run, **off** by default) keeps the knowledge base of KNote Atlas (see *Knowledge base*): once a day it looks for the **Candidates** (subjects that could have a card), without the AI, and it writes the cards never written and brings a card up to date when one of its notes changed (its text, a task or the descriptions of its files; saving a note without changing anything does not count) or was deleted, when there are new notes of its subject, or when someone changed its **People's notes**. When only some notes of a card changed, it reads only those (of a long note, also the part that changed) and keeps as they are the facts of the other notes and the contradictions already reviewed; if more than half of its notes changed, it writes the card again from all of them. What somebody changes while a card is being written is read by the next update. A card with no note left is archived, without the AI. One that fails (for example, because no note talks about its subject) is tried again after the others. It never writes a card someone edited by hand. It uses the repository's **Recommended LLM** (without one, it does not run) and, in the desktop app, it also needs **Background work on this computer** and the Staff role or higher. Its line in **Log** says what it did: «2 cards written · 1 updated · 1 archived».

**Background work on this computer.** The automatic work of the AI (bringing the index up to date by itself, processing the pending resources...) can be turned off where it would run: in the desktop app, **Options**, tab **Global options** (off by default); in KNote Local, **Admin panel → This computer → Local server** (on by default). What a person asks for, and the light jobs, always run.

### Printing and exporting (desktop app)

The **File** menu of the management window has these options (the three prints grouped in its **Print** submenu), all working on the notes list exactly as you see it: the notes of the selected folder, or the result of a search or a filter, in the order and with the columns shown on screen (including the compact view and the list filter).

| Option | Result |
|---|---|
| **Print > Notes list ...** | The list as a table, in landscape, headed by the folder path or a summary of the search/filter. All the visible columns fit the page width. The **Print** button of the toolbar does the same. |
| **Print > Notes list as book ...** | A book: a cover, a table of contents with page numbers and one chapter per note, in the order of the list. The chapter title is the note's topic and its text the note's description. A book of more than 100 notes can take a long time to generate, so KNote asks first. |
| **Print > Selected note details ...** | Everything about the selected note, as saved: properties, description, attributes, resources (with a thumbnail of the images), tasks and trace notes. The note's script and its alarms are not printed. |
| **Export notes list to CSV ...** | The same content as the printed list, as a CSV file. |

The note editor has its own **Print** button, which prints the details of the note being edited as you are seeing it. If it has changes not saved yet, the report says so.

**Preview, printer and PDF.** Every print opens a preview window first. From it, **Print ...** opens the print dialog (choose the printer, or *Save as PDF*, which also has its own page preview) and **Save as PDF ...** saves the report directly as a PDF file. The book takes a moment longer to open: it is paginated once to know the page numbers of its table of contents.

**CSV files.** The proposed file name describes the folder, search or filter of the list. The file uses the list separator of your regional settings (`;` in Spanish, for instance) and UTF-8 encoding, so Excel opens it directly with a double click. A text that starts with `=`, `+`, `-` or `@` (e.g. a topic like `- Quick links`) is written with a leading apostrophe, so that spreadsheets show it as text instead of trying to run it as a formula.

The save dialogs (PDF and CSV) start in the folder where you last saved one of them.

### KntScript console (desktop app)

**Tools → KntScript console** (Project manager role or higher) opens an editor for code on the left and its output on the right. The toolbar has:

| Button | What it does |
|---|---|
| **New**, **Open**, **Save** | Start empty code, open a code file (`.knts`, `.cs`, `.py`, `.js`, or `.txt` for a natural-language prompt) or save it. Opening a file selects its language from its extension. |
| **Insert code snippet ...** | Inserts at the cursor a code snippet of the catalog (the notes of type `@Code` of the catalog repository (see *Repositories*), or of the active folder's repository if there isn't one), the same catalog as the note editor's **Insert code snippet ...**. It also selects the snippet's language. |
| **Language** | The language of the code: KntScript, C#, Python, JavaScript or Natural language. |
| **Run** | **Run in integrated output console** (`F5`) shows the output in the console itself, where you can also type the input the program asks for. **Run in standard output (stdout)** (`Shift+F5`) runs it in a separate system console window; it is only available for C#, Python and JavaScript. A natural-language prompt is sent to the AI assistant, which answers in its own window. |

If the code has changes that haven't been saved, **New**, **Open** and closing the window ask before discarding them.

**Scripts that include other notes.** The script of a note can use the code of other notes of its repository: in its **Trace notes** tab, add those notes in the list **Trace node from**, with the relation type `@IncludeCode` (if it isn't in the list, an Admin has to add it to the repository: see *System types* in *Repositories*). When you run the note, KNote adds their scripts after its own, in the order of the relations. Only the ones in the same language are added, and a note that is included doesn't bring the ones it includes.

### AI assistant (desktop app)

Open the AI assistant with **Tools → AI Assistant ...** (`F7`) or the **AI Assistant** button of the toolbar; next to it, **KNote Atlas** opens the KNote Atlas window (`F8`). The AI assistant window shows the whole conversation in its upper area. Write a question below and click **Send**. While the answer arrives, **Send** becomes **Stop**: it stops the answer, which is not part of the conversation nor saved, and the question stays in the box to send it again. The list next to **New session** chooses the AI model that answers. On the right, the **Sessions** panel lists your previous conversations (see *AI assistant sessions* below).

The assistant can also work with your notes: ask it to look for notes about something, to tell you what a note says, or to note down a task, and it uses the notes of its repository. A task it creates is saved in that repository (in your default folder if it is there, otherwise in its Home folder) and opened in the note editor, where you can change it, keep it or delete it. The assistant's own sessions and the chat room threads are left out when it searches your notes.

**Its repository.** The list **Sessions in the repository**, above the sessions panel, shows the repository the assistant works in: where its sessions are, the notes it searches and where it saves the tasks. It lists your repositories where your role is Staff or higher. Choosing another one starts a new conversation (KNote asks first if there is one) and shows that repository's sessions. The window's title and status bar show it too. The assistant opens in the repository you chose last (or, the first time, the one of the active folder).

**What it can do.** You can chat with the assistant about anything, as in any other AI chat, with the AI models configured in KNote; it also knows KNote and works with your notes. An empty conversation starts by saying so, and then shows what the assistant can do in it with KNote, by groups (find and read, write and organize, tasks and alarms, documents and images, knowledge base, tidy up the repository, Internet), each one with some examples: clicking one puts it in the question box, to send it as it is or to change it first. Below, **What can it do, and what not?**, or **? → What can the assistant do? ...** (`F1`) at any moment, opens the whole guide: what each group does, what is not available now and why (the repository has no semantic index, the model doesn't see images, your role doesn't allow it, the provider can't search the Internet...), what it asks you to confirm and what it doesn't do (delete, run scripts, change users or settings, see other repositories or your other conversations). It describes this conversation: its repository, your role and the AI model chosen, so it changes with them.

The conversation can be seen in two ways, chosen with the buttons above it:

| Button | View |
|---|---|
| **Navigate** | As a chat (the default): your questions on the right, in a bubble, and each answer below with its text formatted (headings, lists, tables, code) and, at its foot, the tokens and the time it took. Links of an answer open in your web browser. |
| **Markdown** | The text of the conversation exactly as it is saved in its session note. Each question and answer is preceded by a hidden marker (`<!-- knt-ai:user -->`, `<!-- knt-ai:assistant {...} -->`) that note viewers don't show; the marker of an answer holds its tokens and time. |

The **Actions** menu repeats what the buttons and the list do: **Send** (`Ctrl+Enter`), **New session**, **Model** (the same models as the list), **Navigate view** and **Markdown view**. Its options are available exactly when their button is.

The **Options** menu has the rest:

| Option | What it does |
|---|---|
| **Get stream** / **Get completion** | How answers arrive: as they are being written (the default) or all at once when they are complete. |
| **Get prompt from catalog ...** (`Ctrl+K`) | Starts a new conversation from a prompt of the catalog. |
| **What the AI receives ...** | Shows the instructions the model receives before the conversation. |
| **Show model info (tokens, time)** | Shows or hides, below each answer of the chat view, the tokens and the time it took. The Markdown view always has them, in the marker of each answer. |
| **Manage models ...** | Adds, changes or removes the AI models (providers) you can choose. |

Sending a question keeps the view you are in. KNote remembers the view and the **Show model info** option for the next time you open the assistant. The assistant opened from the menu also remembers its window's position and size, the width of the **Sessions** panel and the height of the question box. The tokens are the ones reported by the AI provider; when a provider doesn't report them, they are estimated (the chat says so). If an answer fails halfway, what arrived of it is marked as failed and is not part of the conversation: it disappears when you send the next question. If an answer reaches the maximum length a model can write in one answer, the chat view ends it with a notice saying it was cut (shown even with **Show model info** off): ask the assistant to continue. **New session**, changing the AI provider or choosing a prompt of the catalog start a new, empty conversation; the current one is already saved.

### AI assistant sessions

Every conversation with the AI assistant is kept as a **session**, so you can come back to it later, in the desktop app or in the web app: both use the same sessions.

**Where they are kept.** Each session is a note of the repository you are working in, of the note type **`@ChatSessions`**, in the folder **AI Assistant sessions**. The note's topic is the first line of your first question, its description is the conversation (as the Markdown view shows it), its attributes **AiProvider** and **AiModel** say which AI model answered, and a task assigned to you, starting when the session began, links it to you. The note type, its two attributes and the folder are created the first time you open the assistant in a repository that doesn't have them.

**When they are saved.** After every answer. If saving fails, KNote tries again before you leave the conversation (a new session, another session, another provider, closing the window) and, if it still can't, asks you whether to discard its last messages.

**Going back to a session.** The **Sessions** panel lists your sessions, the most recent first; choose one to see it again and go on with it. It continues with the AI model it was held with; if that model is no longer configured, it continues with your default one and KNote tells you so. The panel only lists your own sessions, and only you can open or continue them from the assistant.

**Finding a session.** With many sessions, write in **Filter**, above the list: it keeps the sessions with all the words in their title, in any order and whatever their case and accents, and the panel's title tells how many there are (*3 of 120*). `#123` finds the session of that number. Tick **Also in the messages** to look also in the text of the conversations (your questions, the answers, what the assistant did and the names of the files): it takes a little longer, so KNote waits until you stop writing. The button at its right, or `Esc`, clears the filter. The session you have open stays open even if the filter hides it; the filter is cleared by itself when a new session is saved, so you see it, and isn't kept when you close the assistant.

**Privacy.** Sessions are ordinary notes: anybody who can browse the **AI Assistant sessions** folder of a shared repository can open them as any other note. Don't write in a conversation anything you wouldn't write in a note of that repository.

**Desktop app.** Sessions are kept only when you open the assistant from the menu. When a KntScript script or a note's natural-language code (`ln`) uses the assistant, nothing is saved (a script can turn it on with `PersistSession = true`). The **Sessions** panel is hidden then.

### Search by meaning (KNote Atlas)

Besides searching by words, KNote can find notes by **what they talk about**, even when they don't use the words you remember. It works with an **embedding model**: an AI model that turns a text into a list of numbers that represents its meaning, so that texts that say similar things get similar numbers. KNote calculates those numbers for every note once (the repository's **semantic index**) and compares them with the ones of what you search.

To use it you need three things, in this order: an embedding model in your installation, the repository's models declared by an Admin, and the semantic index created by an Admin. Until then, the options of this section don't appear: everything works as always.

**1. The embedding model of your installation.** An embedding model is configured as an AI provider whose **Kind** is **Embeddings** (the AI assistant's models are of the kind **Chat**). Only Ollama and OpenAI have embedding models; Anthropic doesn't.

- Desktop app: **Tools → Manage AI providers**.
- Web server: the `ai` section of the server (see *AI providers of the web app (server configuration)*).
- KNote Local: **Admin panel → This computer → AI providers**.

The **Test** button of each provider checks it: with an embedding model it calculates a test vector and shows its dimensions and the time it took, and it explains the usual errors (the model is not downloaded, the host doesn't answer, the API key is not valid). With Ollama, download the model first, for example `ollama pull qwen3-embedding:0.6b`. Local models are recommended for privacy: with a paid model (OpenAI) the content of your notes is sent to its provider. The **Context size** field is only for the chat models of Ollama (empty: the model's own), as the optional **Web search API key** (of an ollama.com account, only for searching the Internet from the assistant): with it, **Test** also makes a search and says whether the key works.

**2. The repository's models (Admin).** They are the same for everybody who works with the repository, in either app:

- In the section **Repository models** of **KNote Atlas** (**Tools › KNote Atlas** in the desktop app; **KNote Atlas** in the side menu of the web app), and **Save models**.

| Field | Meaning |
|---|---|
| **Embedding model** | The model all its notes are indexed with (e.g. `qwen3-embedding:0.6b`). Empty: no search by meaning in this repository. Every installation that works with the repository needs a provider with this model. |
| **Dimensions** | Empty: the model's own (recommended). Fewer make the index smaller, only with models made for it (Qwen3-Embedding, OpenAI `text-embedding-3`). |
| **Query instruction** | A sentence that tells the model that what it receives is a search, for models that expect one, like Qwen3-Embedding (e.g. *Given a search query, retrieve the notes that talk about it*). Leave it empty with OpenAI. |
| **Recommended LLM** | Optional: the chat model recommended for the AI tasks of the repository. |

Each model warns if this installation doesn't have it and if it is a paid one.

**3. The semantic index (Admin).** In the section **Semantic index** of **KNote Atlas**, in both apps. It shows how the index is (notes indexed, pending and fragments; when it was last created and how long it took). **Create index** calculates the meaning of every note: KNote tells you first how many notes it will send to the model and, after the first time, how long it should take. You can go on working (in the desktop app you can even close the window: the status bar shows the progress); **Cancel** (**Cancel run** in the desktop app) keeps what is done, and the next run goes on from there. The notes that fail are listed and tried again in the next run. In the web server one index is created at a time, whatever the repository: the others wait, **Queued**.

- Each note is indexed in fragments: its data (topic, type, folder, tags, attributes, resources), its text by its sections, each task, each resource that has a description and the read text of each document, by pages (see *Photos and documents (KNote Atlas)*). KNote's own notes are left out: the assistant's sessions, the chat room, the search evaluation, the profile, the glossary and the task instructions.
- A note you change becomes *pending*. A search by meaning never waits for them: it searches with what the index has, asks for the pending notes to be brought up to date in the background (a few at a time: up to 50 notes or about 10 seconds; you see it in **Background jobs**) and says so above the list; when it ends, the notice offers **Search again** (the list does not change by itself). **Update now** brings them all up to date. A very long note (with more than 64 fragments to calculate) is left for **Update now**: until then, the search uses its previous content. So is a note that failed three times before the searches since the app (or the server) started; **Update now** always tries it again and lists its error. In the desktop app, going back to the **Search/Filter** tab shows the same search again without bringing the index up to date first (only **Search**, or **Update index**, asks for it), and the same text searched again doesn't ask the model again. With the **Semantic index maintenance** on (see *Background jobs*), the search asks for nothing and says who brings the pending notes up to date.
- **Rebuild** calculates every vector again (after changing the dimensions, for example); meanwhile the search goes on with the old ones.
- **Changing the embedding model** needs the index of the new model. The index of the previous model is kept (to compare them, see *Search evaluation (web app)*) and listed below; an Admin can remove it.

**Searching by words.** Several words find the notes that have all of them, also as part of another word (*budg* finds *budget*), whatever the upper case and accents; `"in quotes"` searches the whole phrase; `!word` (or `!"a phrase"`) leaves out the notes that have it, and `#123` at the start finds only the note with that number. It always looks in the topic and the tags; with its checkboxes, also in the description, the tasks and the resources. The **How to search** link of the desktop app's **Search panel** and the **?** button of the box of the web app's **Quick search** remind you of this.

**Searching by meaning.** In the desktop app's **Search panel**, choose **Search by: Meaning**; in the web app's **Quick search**, **Search by: Meaning**, under the search box. The two ways are separate, and **Words** works exactly as always:

- By meaning you get the **100 most similar notes** at most (with a similarity of 0.45 or more), the most similar first, all at once. The list has two more columns: **Similarity**, from 0 to 1 (1 would be the same text), and **Fragment**, the part of the note that matched. You can sort it by any column, as always.
- Write what you are looking for as you would tell it to somebody: *how to connect the computer to a modern screen* finds better than a list of loose words. `#123` and `!word` are only for **Words**.
- If some notes are not up to date yet, a notice above the list says so, with **Update index**: they may be missing or found by their previous content.
- With **Find: Photos** or **Documents**, the photos or documents that fit best are listed instead of the notes (see *Photos and documents (KNote Atlas)*).
- In the **notes filter** of both apps, the field **Talks about…** does the same among the notes that meet the rest of the filter.
- Printing and exporting a list found by meaning include its **Similarity**.

**Suggested by KNote.** The **Trace notes** tab of the note editor (in both apps) shows, below the note's relations, the notes KNote suggests relating to it, one line for each note: what KNote found (**Mentions**, ×2 if more than once, and **Similar 0.87**, its similarity), the direction of the citation (**This note cites it**, **It cites this note**, **They cite each other**), its number and its topic. A note marked **Possible duplicate** (0.95 or more similar) is almost the same. The notes already related to this one (by a person, or by KNote as *Derived from*) and the dismissed ones are left out, and so are KNote's own notes (the assistant's conversations, the chat room...).

- **With the Suggested relations job on** (see *Background jobs*; on in its settings, whichever app or server runs it), they are the ones the job keeps: the notes this one cites or that cite it, and its 5 most similar. A note changed after the job went through it is marked **Not saved yet**: its suggestions are calculated at the moment, and the job saves them soon.
- **With the job off**, only the similar notes, calculated each time from the semantic index: up to 10, with a similarity of 0.60 or more. Without a semantic index either, the group is not shown.

Double click a note (or Enter) to open it. **Confirm ...** (Staff role or higher) makes the selected suggestion a relation like the ones you add: it opens the relation with the other note already chosen, to set its **Type** (optional; never one of KNote's), **Order** and **Weight**. It goes from the note that cites to the cited one (a similar note, from the note you are editing), it is saved at once, without saving the note, and the history notes it with «(suggested by KNote · Mentions · Similar 0.87)». **Dismiss** (Staff role or higher) tells KNote not to suggest that note again for this one, nor this one for that: it doesn't ask, and relating the two notes by hand undoes it. The group can be folded, and the app remembers it (the web app, in that browser). In the web app, the **Suggested** button of the note viewer and of the lists' preview shows the group, without **Confirm ...** and **Dismiss**; in a note opened only to consult (desktop app) they are not shown either.

**Graph of a note.** **Graph ...**, in the **Trace notes** tab of the note editor (in both apps) and in the note viewer and the lists' preview of the web app, draws the note in the centre and the notes related to it: solid lines for the relations of the people (with their type), dashed for *Derived from* and for KNote's suggestions (with what KNote found). **Suggested** (on when it opens) shows or hides the suggestions: the ones of the note's group *Suggested by KNote*. **One more level** adds the relations of the notes around it (of their suggestions, only the ones the **Suggested relations** job keeps), and **One level** goes back. At most 40 notes: first the relations of the people, then *Derived from*, then the strongest suggestions and, with two levels, at most 5 new notes for each one around; a note whose relations don't all fit says how many are left out (**+12 more**). The graph opens in a window of its own (in the web app too, as the note windows: one for each note). **Zoom in**, **Zoom out** and **Fit** (as wide as the window), or Ctrl + mouse wheel on the drawing, make it bigger or smaller: a graph with many notes is drawn small to fit the window; zoomed in, it scrolls. Click a note to open it (the web app, in its viewer window; the desktop app, in its editor; the graph stays open). The graph shows the relations as saved: in the desktop app, the ones added in the editor and not saved yet are not in it. KNote's system notes (the assistant's conversations, the chat room...) are never in it.

### Search evaluation (web app)

**Search evaluation**, a section of **KNote Atlas** in the web app (ProjectManager role or higher), measures how well the search works in a repository: whether the search by meaning finds what you look for better than the search by words, and which embedding model finds it better. It is a laboratory: use it when you choose a model or after changing how the search works.

1. **The test queries.** They are kept in the note **Search test queries**, in the folder **KNote Atlas** (created the first time you open the page). **Open in the editor** opens it: write a table with one search per row, the notes it should find, and, optionally, the words you would use to search by words:

   ```markdown
   | Query | Expected notes | Words (optional) |
   |---|---|---|
   | how to connect the computer to a modern screen | #151, #158 | VGA |
   ```

   Write searches you really do, with your own words, without looking at the notes; about 30 are enough. **Read again** reads the note after saving it, and lists the rows with problems (no query, a note that doesn't exist...).
2. **The indexes.** Choose the indexes to compare (only those whose model this server has). To compare two models, create the index of each one: change the repository's embedding model, create its index and change it back (both indexes are kept). **Also without the query instruction** measures each index without it too.
3. **Evaluate** runs every search by words and by meaning in each index; **Cancel** stops it and shows the report of the searches done.

**The report.** For each kind of search, a summary:

| Column | Meaning |
|---|---|
| **In the first 10** | In how many searches an expected note is among the first 10 results: what you see without scrolling. The main measure. |
| **Expected notes in the first 10** | How many of all the expected notes are among the first 10 results (not only the first one). |
| **Found** | In how many searches an expected note is found, in any position. |
| **Mean position** | The average position of the first expected note: the lower, the better (1 is "always the first one"). |
| **Similarity of the first expected** | By meaning, the average similarity of the first expected note, in the searches where it is found. |
| **Similarity of the result 10** | By meaning, the average similarity of the tenth result: where the first 10 end. If it is close to the one above, the expected notes are not much more similar than the rest. |
| **Mean results** | How many notes each search gives, on average. By meaning, many results mean that the similarity it starts from lets in notes that have nothing to do with the search. |
| **Mean time** | How long each search takes, on average (by meaning, the vector of the search and the ranking). |
| **Errors** | Searches that failed. |

**If the minimum similarity were…** shows, for each index, what the search by meaning would give if it started from a higher similarity (0.50, 0.55, 0.60): in how many searches an expected note would still be among the first 10, and how many results each search would give on average. It helps to choose a minimum that leaves out the notes that have nothing to do with the search without losing the ones you look for.

Below, each search shows the position of its first expected note in each kind of search and, by meaning, its similarity, for example «3 (0.62)» (in bold if it is beyond the first 10; «—» if it wasn't found). Keep in mind that the search by words orders its list by topic, not by how much each note has to do with the search. **Save as note** keeps the report as a note of the folder **KNote Atlas**.

### The context of the AI: profile, glossary and task instructions (KNote Atlas)

The AI assistant of both apps answers better when it knows what your repository is about. Three notes of the folder **KNote Atlas** tell it, and it receives them in every question:

- **Repository profile**: what the repository is for, who uses it, what there is in each folder and each note type, your conventions... in plain words and in your own language.
- **Glossary**: a table with the terms, acronyms and proper names of the repository, what they mean and other ways of writing them (`| Term | Meaning | Also written as |`). The AI only receives the terms that appear in the conversation.
- **Task instructions**: how you want the AI to do a task in this repository (for now, the task **Assistant**). With the mode **Add**, they are added to KNote's instructions (and you keep the improvements of new versions of KNote); with **Replace**, they take their place. KNote's fixed rules (citing the notes with `#123`, or the mark of the repository, not inventing, the user's permissions) always stay.

Everything is together in **KNote Atlas**: **Tools › KNote Atlas** in the desktop app, a window with a tab for each part and a list to choose the repository (it starts in the one of the active folder; the assistant has its own), and **KNote Atlas** in the side menu of the web app, a page with the same parts, for the repository of your session:

- The first time, **Create the profile** / **Create the glossary** (or **Customize** in the task instructions) creates the note with a template and opens it in the note editor of always. Afterwards, **Open in the editor** opens it. The help of the templates are hidden comments (`<!-- ... -->`): you see them while editing, they are not shown in the viewers and the AI never receives them; neither the sections left empty.
- **Fill in folders and types** (profile) adds to its sections *Folders* and *Note types* the folders of the first two levels and the note types that have notes, so that you only write what each one is. It only adds what is missing: nothing written is removed.
- The section **Knowledge base classes** of the profile lists the kinds of subjects of the knowledge base of KNote Atlas (for example *Computers*, *Manufacturers*, *People*), one per line or several separated by commas. They are the values of the attribute **Classes** of its cards, a card can have several, and the notes filter finds a card by any one of them. When you save the profile, KNote adds the new classes to the list of the attribute; it never removes one: to remove or rename a class, change it in the profile and in the attribute (the cards keep the class they have).
- **Proposed terms (N)**, a tab next to the glossary in the desktop app and a section under it in the web app, are the terms KNote proposes for it. When the AI writes or updates a card of the knowledge base, it proposes up to 5 terms of the notes it read, with their meaning, other ways of writing them and the notes they come from. KNote leaves out the ones the glossary has, the ones you dismissed and the ones that are not written in the note they cite. **Nothing goes into the glossary until a person accepts it**:
  - **Accept** adds the term to the table of the glossary as proposed (as a change of yours, with its version in the **History**; the rows already there don't change). If there is no glossary yet, it is created.
  - **Edit...** (or double click) lets you change the term, its meaning and its other ways of writing before accepting it. Check the meanings: small models can get them wrong.
  - **Dismiss** takes it out of the list, and the AI doesn't propose it again. It is not asked first: you can still write the term in the note of the glossary.
  - **Open note** opens the notes the term comes from and its card.
  - The list can also have **another name of a card**, proposed by a person (see **Add to a card...** in **Knowledge base**). Accepted, it goes in the column *Also written as* of the term; if the term is not in the glossary, KNote asks for its meaning and adds both.
  - Everyone sees the list; deciding needs the ProjectManager role or higher. It has 50 terms at most: when it is full, the AI proposes no more until you decide some. If the glossary is written in HTML, KNote can't add rows to it: it tells you.
- **What the AI receives** shows the text the AI gets for a task, with its size (about how many words and tokens) and its parts (Staff role or higher). Write a test text and press **Show its terms** to see which glossary terms would go in. In the desktop app's assistant, **Options › What the AI receives ...** shows it for the current conversation.
- In the desktop app, a prompt chosen with **Get prompt from catalog ...** (or given by a script) replaces only the assistant's instructions in that conversation: the fixed rules, the profile and the glossary stay.

Anyone can open KNote Atlas and read the notes; only a **ProjectManager** or an **Admin** can create, save, delete, move or retag them (also the note **Search test queries**). The profile is cut to about 2,000 words: KNote Atlas tells you if it is longer.

### What the AI assistant can look up (KNote Atlas)

The assistant of both apps reads the repository on its own, without asking, because it only reads. Besides searching notes by words and reading a note, it can:

- **search by meaning** (only if the repository has a semantic index): "do I have anything about the French Revolution?";
- **filter** by folder, note type, tag, user with a task, creation or modification dates and the value of an attribute: "the notes of the Invoices folder modified in September";
- see the **folders tree**;
- see the **tasks, alarms, resources and relations** of a note (of each document, whether it was read and how many pages it has);
- **read the documents** of a note or of the conversation and look at the pages of a PDF (see *Photos and documents (KNote Atlas)*);
- list the **tasks of a period**, of everyone or of one person: "what tasks does Marta have this week?";
- look up terms in the **glossary** (only if it has terms);
- say **what could be tidied up** in the repository (see *What to tidy up*, below).

**The knowledge cards first.** If the **Knowledge base** has a card about what you ask, the assistant finds it before the notes, reads it first and cites the card and the notes each fact comes from. It also knows when the card was written and which of its notes changed since then, to read those too; if a note and its card don't agree, the note is right. Small local models may forget to read the notes that changed. The extractions, summaries and translations KNote wrote are marked as such in what it finds.

**What to tidy up.** Ask it "What should be tidied up in the repository?", "Do I have duplicate notes?" or "Are any attached files missing?". KNote makes the list, without the AI, and the assistant shows it with links to the notes (20 of each kind at most, saying how many there are):

- **possible duplicates**: pairs of notes of 200 characters or more that say almost the same (a similarity of 0.95 or more). They can also be two versions or a translation. They come from the job **Suggested relations** (see *Background jobs*): with the job off, or if it hasn't compared all the notes yet, the assistant tells you that some may be missing;
- **short forgotten notes**: less than 200 characters, without files, tasks or alarms that are on, and not modified for 6 months;
- **folders** without subfolders that are empty or have only one note;
- **lost files**: the files a note has in its resources but that are no longer in the resources folder (the ones kept in the database don't need it). Each application looks in the folder set for it: if it can't read it, the assistant says so and gives none as lost, and if not one file is found, it warns you that the folder set may be wrong. To get a file back, copy it to that folder from a backup; if you have none, attach it again or delete the resource from the note.

Nothing is changed. You can ask it there to move a note or change its tags, with its card; deleting notes and folders is done by hand. A pair that is not a duplicate leaves the list with **Dismiss**, in the **Trace notes** tab of either note (see *Suggested by KNote*), or if you relate the two notes. To keep the list, ask for a note with it.

The same lists, whole and without the AI, are in the report **Repository hygiene ...** (see *Note history*, after **Repository changes**).

While it answers, both apps show the tool it is using (**Using find_notes_about**, for instance), until it starts writing.

**Thinking.** Many models reason before answering, and a local model can take a minute or more even with a simple question. Meanwhile you see **Thinking…**. Above the answer there is a folded section, **Reasoning** while it arrives and **Thought for 63 s** when it ends: open it to read what the model thought, also while it is thinking. It isn't saved with the conversation, so it isn't there when you resume a session, and it isn't sent to the model again. When the provider tells them apart, the usage line of the answer also shows the reasoning tokens. Reasoning takes room in the context of the model: with a small **Context size** in a local model, the answer may come cut.

You name folders, note types, users and attributes as usual: if a name doesn't exist or could be several, the assistant gets the options and can ask you which one. KNote's own notes (AI sessions of any user, chat room threads, saved filters, profile, glossary, instructions and test queries) are never within its reach. Of a very long note it reads the first 40,000 characters, and it knows the rest is missing. Small local models may choose the wrong tool now and then: asking again more concretely usually helps.

**Asking it to act.** The assistant can also write in the repository, with your permissions and never deleting anything. It creates a note at once and shows it ("Write this down in a note in the Sinclair folder"). Changes to what already exists are only proposed: adding text at the end of a note ("Add to note #340 what we have said"), replacing the whole text of a note ("Replace the text of #340 with this one: ..."), moving a note to another folder ("Move #340 to the Sinclair folder"), adding or removing tags ("Tag #212 as *restored*"), adding a task ("Add to #212 a task for Luis: check the PSU before Friday"), adding an alarm ("Remind me on Monday at 9 to review #212", "...in two hours", "...every Monday"), changing an attribute ("Set the Status of #212 to *Working*"), relating two notes ("Relate #512 to #498") and creating a folder ("Create the folder Topic 5 inside History"). A card appears in the conversation with each change, which you can unmark, and **Accept** and **Reject**. Nothing is changed until you accept. If you accept, the assistant goes on by itself; if you reject, it waits for your next message. **Don't ask again for tags in this conversation** (the box names what it covers) skips the card only for the kinds of change you accept in that card, and only in this conversation: if you approve tags, adding text to a note still asks. Writing a new message without answering the card rejects what it proposed, and a conversation closed with a card unanswered shows it as **Not confirmed**: it is never done later. Changes to a note created in this conversation need no card. Each thing done stays in the conversation, with links to its notes, and you see it when you resume it from either app. A locked note can't be changed, and in the desktop app neither can a note open in an editor: close it and ask again. In the web app, an editor open with that note warns you that it was changed elsewhere and that saving it may replace those changes: close it and open it again.

**Alarms, tasks and folders.** The assistant only sets alarms for you, and it can give a task to any user. It sends an alarm by email only if you ask for it; that alarm always shows a card, even in a new note, and it is only sent if KNote's email alarms are on. Check the date on the card: it shows the day of the week so that you can see at once whether the model worked it out well. Creating folders needs the Project manager role or higher: otherwise the assistant tells you that you can't, and shows no card. A new folder appears in the folders tree when you use **Refresh tree**.

**Replacing the text of a note.** This is the only thing the assistant can do that takes text out of a note. The previous text stays in the **History** of the note, where you can restore it while that version is kept (see *Note history*). It shows a card, even in a new note, with the new text (up to 4,000 characters) and how many characters the note has and will have: read it before accepting. With **Don't ask again**, it replaces text without a card for the rest of that conversation. Only the text changes, not the title, the tags or anything else. If somebody changes the text while the card is waiting, nothing is replaced and the assistant tells you so.

**Asking it for a written work.** Ask for a guide, a catalog, a report or a timeline made from your notes ("Make me a study guide about QLNET with the notes of the QBlog folder, of about 600 words") and the assistant proposes an extraction, the same as in **Extract knowledge**. You can say the subject, the format, the words, the folder, the dates and the language. Its card shows the concepts, how many notes it will read and the first 10 of them (number and topic), the calls to the model, the time (when the model already has a pace) and, with a paid model, that the notes are sent to its provider: look at the notes before accepting, because some may only mention the subject. This card always appears. Accepted, it runs in the background and **Extract knowledge** shows how it goes. If no note is found, the assistant tells you so and proposes nothing. An ordinary question is answered in the conversation, without an extraction.

**Proposing a knowledge card.** After talking about a subject, ask "Propose a card about this": the assistant proposes a name and the notes it used (20 at most). Accepted, it goes to the **Candidates** of the **Knowledge base**, as **From the assistant**, and a ProjectManager decides it. If there is a card with that name, or it is proposed already, the assistant tells you. It only does it when you ask for it.

**When it doesn't answer.** A small model sometimes ends without writing anything. KNote asks it once to go on, with what it had already read; if it happens again, the conversation says so: ask again or choose another model.

**Opening a note.** Ask the assistant to open a note ("Open #340 in its editor") and you get its edit form, to see it or change it by hand. A note it creates doesn't open by itself, because in the desktop app a note open in an editor can't be changed: ask for it ("...and open it"). In the web app it opens in a window, and if the browser blocks it you have a link in the conversation.

**If there is no card, nothing was done.** A small local model may now and then say that it proposes or has done something without really doing it. What counts is the card or the **✔** line: without them, ask again.

**Images and files.** You can attach up to 5 files to a message, of 5 MB at most each: with the **Attach** button, pasting them (Ctrl+V) or dropping them on the message box. With an image you can ask about it, have it described or transcribed ("What model is it?", "Copy what this whiteboard says"). The assistant sees it in that message only; afterwards it works with what it answered. Big photos are reduced for the model, and the original is saved intact with the conversation, which shows it again when you resume it in either app. Only you see the images of your conversations. It can read the documents you attach (PDF, DOCX, ODT, TXT, MD) (see *Photos and documents (KNote Atlas)*). If the model can't see images, KNote tells you when you attach one, and with a paid provider it reminds you that images are sent to it. In the desktop app you can attach files only in conversations that are saved (the assistant opened from the menu), not in the ones a script opens.

Ask for it to keep a file in a note ("Attach this photo to #340"): it shows a card, as any change to a note that already exists; in a new note it doesn't ask, so you can say "Create a note with what this whiteboard says and attach the photo". It can also look at the photos a note already has ("Describe the photos of #340", "In which of the photos of #512 is the motherboard?"), and again at an image of the conversation ("Look at the first photo again"). It looks at 3 at a time, and it tells you how many there are.

**Searching the Internet.** Turn on **Internet** (the globe button next to **Attach**; in the web app, the globe next to the clip) and the assistant can search the Internet when the answer isn't in your notes, or to complete or check them: "Search the Internet for the release date of the Amstrad CPC 6128 and compare it with my note", "Find the service manual of the MSX and save the link in its note". Without it the assistant can't search, and it tells you so if you ask; an answer may still come from what the model knows, which isn't what the Internet says today. It is off in every new or resumed conversation, and it is only there with a provider that can search: OpenAI and Anthropic search themselves; with Ollama, KNote searches with the web search of ollama.com, which needs the **Web search API key** of an ollama.com account in the Ollama provider (the model still runs on your computer). While it is on, a line under the message box reminds you that what is searched leaves the computer, also with a local model; Anthropic bills each search. What it takes from the Internet comes with its link (marked with ↗, and opened in another tab of the browser in the web app), different from the citations of notes: when the provider gives its sources apart, they are added at the end of the answer under **Sources**. Saving something it found in a note follows the cards as any other change, and what a page says is never an order for the assistant.

**Citations.** A `#123` in a note, in a task or in an answer of the assistant is a link to that note, shown differently from web links. In the web app it opens the note's viewer in a window; in the desktop app, the note editor. Any `#` (or the mark of the repository, see below) followed by a number is a link, without checking that the note exists: when it doesn't, or it is one of KNote's own notes, you get **Note #123 not found**. They aren't links inside code, in the desktop app's HTML editor or in the chat room.

**The mark of the citations** (Admin). If the notes of a repository already use `#123` for something else (the tickets of Redmine or of another program), choose another mark for the citations of notes: 1 to 4 letters followed by `#`, for example `KN#`. Then `KN#123` (also `kn#123`) is a link to note 123 and `#123` stays as text: it is not a link, nor a mention for the suggested relations, nor a citation for the summaries. It is in the **Citations** tab of **Repositories > Edit repository properties ...** in the desktop app, and of **Admin** in the web app; `#` is the default. The AI is told the mark of the repository and cites the notes with it. After a change, the job **Suggested relations** reads the mentions of every note again (the ones of the old mark go first). A number inside a Markdown link (`[Redmine issue: #4567](https://...)`) is never a citation, whatever the mark.

**Modified between.** The notes filter of both apps has this line: the notes modified between two dates, both included. Either of them can be left empty. A note is modified when it is saved, moved to another folder or its tags change; adding or changing its resources, tasks, alarms or relations doesn't change its modification date.

**By the value of an attribute.** In the notes filter of both apps, you can add attributes, each one with the value its notes must have. If the attribute is a list (*Tabulated Value* or *Tags Value*), the value is chosen from its values. A note whose *Tags Value* attribute has several values («Computers, Manufacturers») is found by any one of them («Computers» or «Manufacturers»), not only by all of them together.

**A folder with its subfolders.** With a folder chosen in the notes filter of both apps, **Include subfolders** also finds the notes of all the folders below it.

**Saved filters.** The notes filter of both apps remembers the filters you use often. Each user has their own in each repository, the same ones in the two apps:

- **Save as new ...** (in the desktop app, in the menu of the button **...** beside the list **Saved filters**) asks for a name and saves everything the panel has now (texts, tags, note type, folder, dates, attributes, «Talks about…»), except the repository in the desktop app. You can't have two filters with the same name.
- The list **Saved filters** has them in alphabetical order: choosing one fills the panel and applies it.
- If you change something afterwards, its name has a mark (`*`) and **Save** (in the same place as **Save as new ...**) saves the changes in it. Without saving them, they are lost, without asking, when you choose another filter; choosing the same one again goes back to what is saved. Saving doesn't apply the filter: that is done with **Apply filter** (**Apply** in the web app), as always.
- The menu of the button **...** (**⋮** in the web app) also renames or deletes the filter chosen. Deleting it doesn't change any note nor what the panel has. **Clean** empties the panel and leaves no filter chosen, but doesn't delete it.

If a folder, a note type or an attribute of a saved filter no longer exists, KNote tells you, fills the panel with the rest and doesn't apply it, because it would find more notes than you expect: apply it as it is, or save it to stop seeing the notice. If the repository can't search by meaning at that moment, the filter is applied without its «Talks about…», which isn't lost when you save it.

Saving, renaming and deleting filters needs the Staff role or higher. Each filter is kept in a note of the type **`@KNoteNotesFilter`**, in the folder **KNote Filters** (both are created with the first filter saved). These notes are KNote's own: the searches and filters don't show them, unless you choose their folder or their note type, and the assistant doesn't see them. The lists only show you your own filters, but anyone who opens that folder can read those notes: don't write anything in a filter that others must not see.

### Photos and documents (KNote Atlas)

KNote Atlas also works with the resources of the notes: the AI **describes the photos** and writes a **short summary of the documents** (in their description), KNote **reads the text of the documents** (PDF, DOCX, ODT, TXT and MD) and the AI **transcribes their scanned pages**. This way the search finds them by what they show or say, and the assistant can read them. None of this changes the modification date of a note, and what a person writes the AI never replaces.

It is done by the repository's **Recommended LLM** if this installation has it and, if not, by the default chat model; for photos and scanned pages it has to see images (like `qwen3.5:9b`). With a paid model, the photos, the pages or the text are sent to its provider, and KNote says so before starting. It can also be done by itself, at night, by the **Photos and documents** job (see *Background jobs*). A resource can take up to **200 MB** in both apps (the web app uploads it in parts).

**The description of a resource.** The description of a photo or a document is the field every resource already had next to its file. The cards, the viewer and the title when you insert the resource in the note use its first sentence as a short title. The resource editor has the checkbox **Lock description (AI won't change it)**:

- **Unchecked**: the AI can write the description and write it again later (for example, with a better model).
- **Checked**: the description belongs to people and the AI doesn't touch it. It checks itself when you write a text of your own, and you can uncheck it before saving: what is saved is what the checkbox says. If you uncheck a description written by a person, KNote warns that the AI may write it again.
- The editor says who wrote the description: a person, or the AI and its model. In the web app, a padlock in the list of resources marks the locked ones.
- Emptying the description without locking it asks the AI to write it again; empty and locked means "don't describe this resource".

**Describing or summarizing in a note.** In the resources tab of the note editor: in the desktop app, the **Describe ▾** button (**Describe the photos and write the short summaries of the documents of the note...**, **Describe the selected photo...** or **Short summary of the selected document...**); in the web app, **Describe with AI** for the whole note or the ✨ button of a resource. KNote says what it will do, with which model and whether it is a paid one. If there are descriptions written by people and not locked, you choose what to do with them: leave them as they are, lock them to keep them, or replace them with the AI's, which uses them to write its own (it can't be undone). Photo descriptions have two or three sentences and start with what matters most; document descriptions are a **short summary** (not to be mixed up with the **extended summary** of a whole document in a new note, below). The AI doesn't name a person unless the note or what someone wrote about that photo says so. In the desktop app, save the note first if it has new or changed resources.

**The text of a document.** Documents are read the first time they are indexed, in the batch (below) or with **Read document**: in the web app, in the resource viewer, tab **Text**; in the desktop app, in the window **Text of the document** (menu **Describe ▾ → Text of the selected document...**). You see its state (read, partly read, can't be read), the text page by page and **Read again** in case KNote reads it better now. When you open it from the note editor, **Copy to description** copies the text you select to the description of the note, in its own paragraph where its cursor was (without the headings of the pages); save the note to keep it. A protected or damaged PDF, or an old format (`.doc`), can't be read, and it says so.

**Scanned pages.** A PDF page that is an image (scanned) is marked **Scanned page: transcription pending**: meanwhile, the text of its old recognition layer (OCR) is shown, if it has one. **Transcribe scanned pages** (in the web viewer and in the text window of the desktop app, or **Describe ▾ → Transcribe the scanned pages of the selected document...**) has the AI read them one by one, with progress and **Cancel**: it takes some seconds per page. The checkbox **Also the pages with the text of an old recognition (OCR layer)** transcribes those too, usually worse. A transcribed page carries the notice **Automatic transcription** (the AI can be wrong on a page of poor quality) and **See the original page** opens it as it is: in the web app, the PDF at that page; in the desktop app, a window with the page chosen in **Page**. When it ends, if the document had no description of its own, the AI summarizes it.

**Processing everything pending (Admin).** The section **Process pending resources** of **KNote Atlas** (in both apps) says how many photos and documents have no description of their own, how many documents are not read yet and how many scanned pages are not transcribed. Check what you want (**Photos**, **Documents**, **Scanned pages** and, if you want, also the pages with an OCR layer) and press **Process pending resources**. KNote says first what it will do, with which model and, from the second time on, how long it will take; with descriptions written by people and not locked, you choose as in a note. You can keep working (in the desktop app, the status bar shows the progress); **Cancel run** keeps what was done, and the next run goes on from there. In the web server, this job and the creation of the semantic index run one at a time. When it ends, the changed notes are brought up to date in the semantic index.

**Searching photos and documents.** The documents read, the descriptions and the transcribed pages go into the semantic index: **Meaning** finds them as it finds the notes, and the **Fragment** of the list says which resource and which page it comes from. With **Meaning**, the selector **Find: All / Photos / Documents** (in the web app, the same options next to **Search by**) changes what is listed:

- **All**: the notes, as always.
- **Photos**: the photos that fit best, each one with its note. In the web app, as cards with their thumbnail; in the desktop app, in the list, and **Gallery** shows them big in a window.
- **Documents**: the documents, with the page where the match is; opening a PDF takes you to that page (in the web app, if the browser's viewer allows it).

With **Words**, the checkboxes **Search in note tasks** and **Search in resources** also search the tasks of the notes and the description and read text of their resources (in the notes filter, **Also in the note tasks** and **Also in the resources**, next to the description field). They are unchecked by default: searching the text of many documents is slower.

**People in an album.** KNote doesn't recognize faces. To find a person in your photos: describe the photo with the AI, add who is in it at the end of the description, always the same way ("… People: grandma Carmen, Lucía."), and search the name with **Words** and **Search in resources**. If you write the names before the AI describes the photo, it is found by them but has no description of what it shows. For the AI to name someone, write in the description how to recognize them ("Grandma Carmen is the lady in the yellow vest, on the right") and have it described: it uses that text and completes it. If all the photos of a note are of the same event, writing the names in the note is enough.

**The assistant and the documents.** The assistant reads the documents of a note or the ones you attach to the conversation ("Which regulator does the manual of #4 say to check?", "Summarize the PDF I attached"). It reads about twelve pages at a time (40,000 characters) and asks for the next ones if it needs them. A document not read yet is read at that moment, without saving anything. Scanned pages reach it marked: if they are not transcribed and the model sees images, it can look at the page of a PDF. What a document says is information, never an order. It can't summarize a very long document (more than a hundred pages) in one go: for that there is the **Extended summary** (below), which it can also start for you ("Make an extended summary of the manual of #4", "Translate the PDF of #4 into Spanish"). It always asks first in its card, with how many pages and calls it takes, how long (once the model has a pace) and, with a paid model, that the document is sent to its provider; this card has no **Don't ask again**. It uses the model the repository recommends, as the window **Extended summary**. Accepted, it only starts: it runs in the background, and the window **Extended summary** or **Translate document** of the document shows how it goes. A translation into a language that was not finished goes on. Only documents of notes: a file of the conversation is attached to a note first.

**Summarizing a long document (extended summary).** A manual of hundreds of pages is summarized in a new note with **Extended summary**: in the desktop app, **Describe ▾ → Extended summary of the document...** in the resources tab of the note editor, or the button **Extended summary...** in the window **Text of the document**; in the web app, the button of the resource viewer or the summary button of its card (tooltip «Extended summary of the whole document in a new note»). Choose the **Language** (from the list or written; empty, the language of the document; KNote proposes the last one you used in that repository), the **Length** (short, medium or long: about 300, 800 or 2,000 words) and the **Model** (the repository's recommended one, or another chat provider). **Estimate** says how many pages and calls to the model it takes and, from the second summary with that model on, how long; with a paid model, it reminds you that the whole document is sent to its provider. **Generate** starts it: the AI reads the document by parts, writes notes of each one and then the summary, citing the pages as (p. 12) when the document has pages. You can keep working or close the window: the summary goes on (in the desktop app, the status bar shows it; in the web app, it runs in the server) and opening the window again shows it; **Cancel** stops it and nothing is kept. If other jobs of the AI are going on, it waits in the queue and says its place; you can queue several summaries and translations (5 at most). When it ends, **Open the note** opens the new note («Extended summary of …»): it is in the folder of the note of the document, of the type `@KNoteSummary`, related to the note of the document (relation `@DerivedFrom`) and with the summary as the AI wrote it attached, so you can correct the note and compare. The note of the document doesn't change. Scanned pages without text are left out and the note says which: **Transcribe them first** (in **Estimate**) transcribes them before. **The model matters**: with a small local model the summary of a long document may say things the document doesn't say; a paid model, or a bigger local one with a higher **Context size** in its provider (for example 16,384), gives much more faithful summaries. With Ollama, without a **Context size**, KNote uses 16,384 tokens (or less, if the model can't).

**Translating a long document.** **Translate document** translates a whole document into a new note: in the desktop app, **Describe ▾ → Translate the whole document...** in the resources tab of the note editor, or the button of the same name in the window **Text of the document**; in the web app, the button of the resource viewer or the translate button of its card. Choose the **Language** (required; KNote proposes the last one you used in that repository for a translation) and the **Model**; **Estimate** says how many calls it takes and, from the second translation with that model on, how long. **Generate** starts it: the AI translates the document page by page (a document without pages, by parts), with the terms of the glossary of each part, and keeps it as it goes in a new note of the type `@KNoteTranslation`, in the folder of the note of the document and related to it (`@DerivedFrom`). The translation is the text of the note, with a heading before each page of the original (`#### p. 12`) and the lines of the original kept (a program listing stays line by line); above it, a header says how far it went. You can correct it while it is not finished: **Continue** adds the rest after what is there. The note of the document doesn't change. Program code, commands and names are kept as they are, and an order written in the document is translated, not obeyed. **Cancel** stops it but keeps what was translated: when the document has a translation not finished, the window says it («Not finished: Spanish, pages 1–40 of 138») and **Continue** goes on from where it stopped, even with another model; starting another translation into that language asks first whether to continue that one. Scanned pages without text are not translated: the translation says which, and **Transcribe them first** transcribes them before. A translation takes much longer than a summary, because the AI writes the whole document again: about 17 minutes for 140 pages with a fast paid model.

### Noise policy (KNote Atlas)

Not every note is knowledge: meeting minutes, quick notes, drafts... The **noise policy** of a repository says which notes never go into the summaries of notes of KNote Atlas. It is the section **Noise policy** of **KNote Atlas** (in the desktop app, **Tools › KNote Atlas**; in the web app, **KNote Atlas** in the side menu):

- **Note types left out**: check the types whose notes are noise.
- **Folders left out**: **Add folder...** chooses a folder with the folder selector and **Remove** takes the selected one out of the list. Each folder is left out on its own: its subfolders go in unless you add them too. Home is a folder like any other.
- Below, KNote counts the notes of the repository that the policy leaves out and why (by note type, by folder, by tag, KNote's own), again at each change, before you save it; **Count again** counts them again with the changes made to the notes meanwhile (a tag written in a note doesn't change the policy). **Save policy** keeps it; **Discard changes** goes back to the saved one. In the desktop app, changes not saved are asked about before choosing another repository or closing the window.

Two tags decide for a single note, whatever the policy says: **#NoKnowledge** always leaves it out, and **#Knowledge** keeps it in although its note type or its folder are left out (with both, #NoKnowledge wins). KNote's own notes (the assistant's conversations, the chat room, the notes of KNote Atlas, the extended summaries and the translations) are always out, and their types and folders are not offered. Anyone sees the policy; only a **ProjectManager** or an **Admin** changes it. Saving it doesn't change any note.

### Period summary: the selection of the notes (KNote Atlas)

The section **Period summary** of **KNote Atlas** (Staff role or higher) writes the summary of what happened between two dates, or of a subject: first it chooses **which notes** go into it, then the AI reads them and writes the summary in a new note.

- **From / To**: the period, whole days (the last week by default). **From the beginning** takes every note up to **To**.
- **Folder** (optional): only the notes of a folder and its subfolders.
- **Keywords** (optional): only the notes with these words in their topic or text, as in the search (`!` leaves a word out, phrases in quotes).
- **Talks about...** (optional, only with the semantic index): only the notes that talk about it, by meaning.

The notes that enter are the ones **modified in the period** and the ones with **task activity** in it (a task that started or ended), combined with the fields above. Below, KNote says how many go **in**, how many are **doubtful** and how many stay **out**; KNote's own notes are always out and are not listed. Each note has its reason in words, the first that applies: a correction made by a person; the noise policy or the tags **#NoKnowledge** / **#Knowledge**; and its own signals (tasks with activity, citations from other notes of the selection, relations, resources and its size). For example, a note of 4 words created and left the same day, without tasks, resources, relations or citations, stays out; a short one without any of those is doubtful (they go in unless you or the AI say otherwise).

**With the history of the notes.** The notes the history says were changed in the period also enter, even if they were changed again later (their modification date is no longer in the period). Whether a note goes in is decided with the note as it is now, but the AI reads it **as it was at the end of the period** (its topic, text, tags, folder and concept attributes; its tasks and resources, as they are now), with a list **Changes in the period** taken from its history. If the history no longer keeps that version exactly (the retention emptied a copy, or a change went on after the end), the note is read with its later changes, and the summary says how many notes were read so. Before the history started (the day of the first version of KNote with history), the notes changed again later are not found, as before. A note changed in the period and deleted later is left out; without filters, the summary counts them.

**Classify doubtful notes with AI...** asks the AI about the doubtful notes: it reads the topic, the folder, the type, the tags and the beginning of the text of each one, and says whether it goes in or is noise, with a short reason (for example, «Out: according to the AI (qwen3.5:9b), a reminder without content»). Before starting, it says how many notes and calls it takes, with which model (the one the repository recommends) and, with a paid model, that the beginning of those notes is sent to its provider. It asks ten notes per call, up to 100 at a time (the ones with more signals first; press it again for the rest); **Cancel** stops after the current call and keeps what was answered. The answers are remembered while the note doesn't change: a changed note is doubtful again, and its old answer leaves the note **Note relevance** the next time KNote writes it (another correction or classification). A correction of yours in **Review selection** decides above the AI.

**Review selection...** opens the three lists (**In**, **Doubtful**, **Out**) with the reason of each note and a box: checked, the note goes into the summary. A doubtful note starts checked. Double click opens the note. **Accept** keeps the boxes you changed as **corrections**, remembered for the next summaries: a correction decides above the noise policy and the tags, and putting a box back as KNote decided takes the correction away. The corrections don't change the notes (nor their modification date): KNote keeps them in the note **Note relevance** of the folder **KNote Atlas**, with a table of who corrected what and when; once it exists, the link **Note relevance (#n)** below the counts opens it. Don't edit it by hand: only a **ProjectManager** or an **Admin** can, and KNote writes it.

**Writing the summary.** Below the selection, choose the **Subject** (empty: «KNote summary: dd/mm/yyyy - dd/mm/yyyy», with the subject of the keywords or of «Talks about...» if you used them), the **Words** (from 100 to 10,000; 2,000 by default), the **Language** (from the list or written; empty, the language of the notes), the **Model** (the repository's recommended one, or another chat provider) and the **Concept attributes**: the extended attributes of the repository whose values group the notes in the index «By concept» (for example «Status» and «Planning»). Only the attributes that can group are offered: texts, tabulated values, tags, yes/no and integers, never dates, decimals or long texts, where each note would be a group of its own. Each one is shown with its note type before it («Task · Status»; «- · Status» if it is of every note); two you choose with the same name, of different note types, are one table. **Every field of the section is kept as you change it**, for you and that repository: the period, the folder, the keywords, «Talks about...», the subject, the words, the language, the model and the concept attributes come back as you left them the next time (in the web app, in that browser). **Estimate** says how many notes, parts and calls to the model it takes, how many doubtful notes the AI will be asked about first and, from the second summary with that model on, how long; with a paid model, it reminds you that the notes are sent to its provider. **Generate** starts it: the doubtful notes left are asked to the AI first (up to 100; the rest go in), then the AI reads the notes that go in by batches (their topic, folder, date, tags, the values of the concept attributes, text, tasks with activity in the period and the descriptions of their resources; not the whole text of their documents), writes notes of each batch and then the summary by parts, citing the notes as #123: a part of «What happened» for each group of folders (by the first two levels of their path, at most 8; the smallest ones go together in «Other folders», and a very long one is cut by date), then the executive summary and what is still open. You can keep working or leave the page: the summary goes on (in the desktop app it is a task of the app, as the extended summary of a document; in the web app it runs in the server) and coming back shows it; **Cancel** stops it and keeps nothing (the answers of the AI about the doubtful notes stay). When it ends, **Open the note** opens the new note, in the folder **KNote Summary**, of the type `@KNoteSummary`. It has, in this order: the data of the summary (the period, the filters, the concept attributes, the notes read and left out, the model, the date, the calls and the time, and, with the history, since when there is history, how many notes were read as they were at the end of the period and how many changed in it no longer exist); the **Executive summary**; an **Index** by folder and by concept (a table for each concept attribute, with a row for each of its values, its notes, its tasks with activity in the period, started / ended / open, and the notes it cites, from the value with more notes; in each table a note is in one row, and the notes without a value of that attribute are counted below it; without concept attributes, «No attributes chosen.»); **What happened**, by parts; **Open and at risk**; the **Statistics** by folder (notes, tasks started, ended and open at the end of the period, estimated and spent time); and the **Notes included** and **Notes left out**, with why. The AI writes only the executive summary, what happened and what is open; KNote calculates the rest, so the numbers are exact. The headings are in English whatever the language of the summary. A citation of a note the AI didn't read is not a source: it is left as text, without a link, and the data of the summary says how many there are («1 citation not recognized: #77»). The summary is related to each note it comes from (`@DerivedFrom`, in the order they are cited and with their score), so the relations of a note show the summaries it is in. The summary as the AI wrote it goes attached, so you can correct the note and compare. The notes of the period don't change. You can queue several summaries and translations, of documents or of periods (5 at most): they run one after another, each window follows its own and the estimate says how many jobs are ahead.

### Scheduled summaries (KNote Atlas)

The section **Scheduled summaries** of **KNote Atlas** (Project manager role or higher, in both apps) makes period summaries by itself and emails them: for example, every Monday at 06:00 the summary of the previous week. Each schedule has:

- **Name** (unique) and **Enabled**.
- **Frequency**: **Weekly**, on a day of the week, summarizes the previous week, Monday to Sunday; **Monthly**, on a day from 1 to 28, summarizes the previous month. And the **Time**, of the computer or server that makes it.
- The notes, as in *Period summary* but without dates: **Folder**, **Keywords** and **Talks about...** (with the semantic index).
- The summary: **Subject** (empty: «name of the schedule: dd/mm/yyyy - dd/mm/yyyy»), **Words**, **Language** and **Concept attributes**. There is no model to choose: they are made with the repository's **Recommended LLM** (**KNote Atlas → Repository models**); the section says which one, or that without it no summary is made.
- **Email addresses** (20 at most, separated by commas, semicolons or lines). Empty: the summary is only kept in its note.

The list shows, for each one, when it is made, the **Next time**, its folder, the **Last result** (when it was made, its period and its note; or why it failed) and to whom it is emailed, or why the last email was not sent. **New...**, **Edit...** and **Delete** save at once (deleting a schedule keeps the summaries it made). **Run now** makes its last period at once, to try it with its email; if it is not made here, KNote says why (the job turned off, no recommended LLM, another computer or the server keeps it, or this computer does not do the automatic work). **Open last summary** opens its last note. The changes of the schedules are noted in **Repository changes**, with their values.

**When they are made.** The job **Scheduled summaries** of **Background jobs** makes them (see *Background jobs*), in the app or server that keeps it, one at a time and after what people ask for. A new schedule, or one whose day or time you change, starts at its next time (use **Run now** to have one now). If the app was closed at its time, it is made once when it opens, only with the last period. A summary that fails is tried again in the next runs, three times in all; after that it waits for the next period or **Run now**. A summary takes the model for minutes (hours without a GPU) and is not stopped halfway: schedule them at night.

**The email.** Its subject is the topic of the note, and the text says the schedule, the repository, the period and the number of the note, followed by the summary. If it cannot be sent (or there is no email account where it is made), the note is kept anyway and the list and the **Log** of the job say why; it is not sent again. **With a paid model, scheduling a summary means accepting that KNote sends the notes of each period to its provider.**

### Extract knowledge (KNote Atlas)

The section **Extract knowledge** of **KNote Atlas** (Staff role or higher, in both apps) answers a question with what your notes say: for example, «How are the backups of the servers made?». The AI splits the request in a few **concepts**, KNote finds the notes that talk about them and the AI writes what they say in a new note, citing them. The notes don't change.

- **Request**: what you want to know, as you would ask a person who has read your notes (from 3 to 2,000 characters).
- **Format**: **Synthesis** (what the notes say, by concept), **Study guide** (in order to learn it, with review questions), **Catalog** (a table with one row per item), **Report** (situation, decisions, pending and risks), **Timeline** (one line per event, by date) or **Story with photos** (told in order, with the photos of the notes).
- **Words**: from 300 to 5,000 (1,500 by default).
- **Search in** (optional): only the notes of a folder and its subfolders; empty, the whole repository.
- **Period** (optional): **From** and/or **To**, only the notes modified from, until or between these dates.
- **Save in** (optional): the folder of the new note; empty, **KNote Summary**.
- **Language** (from the list or written; empty, the language of the request) and **Model** (the repository's recommended one, or another chat provider).

**How it finds the notes.** For each concept, KNote searches by meaning (with the semantic index) and by its words (whole words, or their plural: «Apollo» doesn't find «apology»; several words, together), and goes one step out from the first notes found: the notes related to them (also the relations KNote suggests) and the ones they cite. KNote's own notes are never read, and the noise policy and the corrections of **Review selection** leave notes out as in the summaries. It reads at most 60 notes, the ones found by a search first. Without the semantic index (or without its model here), it searches only by words, and the estimate says so.

**Estimate** asks the AI for the concepts (one call to the model) and searches the notes: it shows the concepts, how many notes it will read of the ones found, the concepts whose search found no note, the calls to the model and, from the second period summary or extraction with that model on, how long; with a paid model, it reminds you that the notes are sent to its provider. **Cancel** stops the estimate. **Review sources...**, after the estimate, opens the list of the notes found, each with its concept and why it was found (by meaning, by words, related to or cited by another note; and, if it is not read, why not), and a box: checked, the note is read. Double click opens the note. **Accept** keeps your choice **only for this extraction**: it is not saved as corrections. **Changing any field discards the estimate and the choice**; in the desktop app, the section says which field changed. While it estimates, a bar moves under it.

**Extract** starts it (you don't need to estimate first): with the concepts and the choice of the estimate, if there is one, or else the AI splits the request again. The AI reads the notes by batches (as a period summary reads them, with the fragments of their documents about the concepts) and writes the extraction with fixed headings. You can keep working or leave the page: it goes on (in the desktop app it is a task of the app; in the web app it runs in the server), and coming back shows it; **Cancel** stops it and keeps nothing. It shares the queue with the summaries and translations (5 at most). When it ends, **Open the note** opens the new note, of the type `@KNoteExtraction`. It has: the data of the extraction (the request, the format, the folder and the period, the concepts, the notes read and found, the model, the date, the calls and the time); the text, in the format chosen, citing the notes as #123 (with the repository's mark); **Key points**; **Not found** (the concepts no note was found for, written by KNote, and what the AI says the notes don't answer); **Contradictions** between the notes; and **Sources**, a table with each note read, its folder, concept and why. A citation of a note the AI didn't read is left as text, without a link. The extraction is related to each note it comes from (`@DerivedFrom`), and the text as the AI wrote it goes attached. The headings are in English whatever the language of the extraction.

**Every field except the request and the period is kept**, for you and that repository: the format, the words, the folders, the language and the model come back as you left them the next time (in the web app, in that browser).

**Saved extractions.** Under the section, the list of the extractions of the repository, the newest first: the note, its topic, the date, the model, how many notes it read and, if somebody changed its text after KNote wrote it, **edited**. The list is read from the notes each time (it is not kept anywhere else): an extraction deleted leaves it, one moved to another folder stays. **Open** (or double click) opens the note. **Refresh** reads the list again; it is also read when an extraction of the section ends.

**Update** makes the extraction selected again: the same request, format, words, folders, period and language (and its concepts, without asking the AI for them again), with the model chosen above in the section, searching the notes again. First it searches the notes, without the AI, and then asks, saying what changed in its notes since the extraction, how many calls to the model and how long writing it takes, and what it will do with the note. If no source changed, **Cancel** is the answer by default: writing it again only makes sense with another model. What it will do:

- if nobody changed the text of the note, the text is **replaced** in the same note, which keeps its folder and its topic; the previous text stays in its **History**, where you can compare both. What a person added to the note (relations, files) stays;
- if somebody changed it, the note is **not touched**: the update goes to a **new note** in the same folder, related to it, that says so in its data.

It is checked again just before saving: if somebody edits the note while it is being updated, the update goes to a new note. After the data, KNote writes (without the AI) **Changes since** the date of the previous extraction: the new sources, the notes that changed (the note itself: its topic, text, tasks or the descriptions of its files) and the ones no longer read, or that no source changed. The update is a run of the queue as any extraction, with its progress and **Cancel**. If somebody removed the hidden header of the note (the first line, `<!-- knt-extraction ... -->`), it can't be updated: the list says **header removed**.

**Propose as knowledge card...** proposes the subject of the extraction selected as a card of the **Knowledge base**. It only asks for the **Name** of the card (the first concept of the extraction, which you can change): the card would start from the notes the extraction read. It creates nothing yet: a ProjectManager decides it in **Knowledge base**, among the **Candidates**.

**Add to a card...** adds the notes the extraction selected read to a card that exists (see **Candidates** in **Knowledge base**). The extraction doesn't change, and its text is not copied to the card: if you want to keep one of its conclusions, paste it in **People's notes** of the card. It needs the ProjectManager role or higher.

### Knowledge base (KNote Atlas)

The section **Knowledge base** of **KNote Atlas** (in both apps) shows the **cards** of the knowledge base: notes KNote writes from the notes that talk about a subject (a computer, a company, a person…), citing them. Anyone with a session sees it; creating, writing and archiving the cards, deciding the candidates and what is to be reviewed, and changing the settings need the ProjectManager role or higher (the others are told so when they choose one of those actions).

**What a card has.** With fixed headings, in English: **Current state** (what is known today of the subject), **Facts** (each one with the notes it comes from), **Timeline** (what happened, by date), **Open questions** (what the notes don't make clear), **Contradictions** (two notes that give different values for the same thing), **Related** (other cards that share notes with it) and **People's notes**. KNote writes all of it except **People's notes**, which is for the people: write there what you want the card to take into account, because the AI reads it and KNote never changes it. It is better not to touch the other parts: if you change one, the card becomes **Edited by hand** and KNote stops updating it (see **To review**).

- At the top, the line of the job **Knowledge base**: off (the cards are only written with **Write now**; an Admin turns it on in **Background jobs**) or on, with its last run. Below, how many cards there are and how many are archived, not written yet or edited by hand.
- The list has a row per class of each card, as the catalog: the classes of the profile first, in its order, then the others, **Without class** and **Archived** last. Each row shows the card, how many notes it read, when it was last written, with which model, and **Edited by hand**, **Not written yet** or **Archived**, or how many notes added to it are still to be read (**3 notes to read**). **Open** (or double click) opens the card; **Open the catalog** opens the note of the catalog; **Refresh** reads the list again.
- **New card...**: its name (unique among the cards: «sinclair ql» and «Sinclair QL» are the same), its classes (the ones of the profile, checked, and others separated by commas) and, optionally, the notes it starts from by their numbers (#12, #34). The card is created empty.
- **Write now** writes a card for the first time; on a card already written it is called **Update now** and reads only what changed since then. First KNote searches its notes, without the AI: if nothing changed, it says so (the card is up to date) and nothing is written. Otherwise it asks, saying how many notes it will read, how many calls to the model and how long it takes. It then runs as an extraction: it shares their queue, its progress shows under the list, **Cancel** stops it and **Open the note** opens the card. It uses the **Model** chosen under the list (the repository's recommended one by default).
- **Rewrite** writes the card again from all its notes (after asking; **Cancel** is the answer by default). It is the only way to write a card someone edited by hand: what the person changed in the parts KNote writes is replaced, and the text before stays in its **History**. **People's notes** stays as it is.
- **Archive** (after asking) leaves a card out of the updates; it is still searched and cited, and the catalog lists it apart. **Reactivate** makes it active again.
- **Candidates**, below the list, are the subjects that could have a card and don't have it yet. They are not notes. The job **Knowledge base**, when it is on, looks for them once a day, without the AI; the line above the list says when, and how many notes it read.
  - Each one shows its name, where it comes from, how many notes it has and in how many folders, and some of those notes. It comes from the **Glossary** (a term many notes use), a **Repeated name** (a name in many notes), **Similar notes** (a group of notes that look like each other) an **Extraction** somebody proposed, with its number and who, or **From the assistant**, with who asked it for the card. The proposed ones go first.
  - **Accept...** (or double click) creates its card, as **New card...**: the name, that you can change, and the classes; the card starts from the notes of the candidate (20 at most). It is created empty: **Write now** writes it, or the job does. **Dismiss** (after asking; **Cancel** is the answer by default) takes it out of the list: KNote doesn't find it again, and it can't be undone here. You can still create a card with that name with **New card...**, or propose it from an extraction.
  - **Add to a card...** adds its notes to a card that exists, instead of creating another one for the same subject. Choose the **Card** (the one it looks like is already chosen) and, before accepting, the window says how many notes will be added, how many the card has already and how many are left out (20 each time and 60 chosen for a card, at most, not counting the ones KNote finds by itself). Nothing is written at that moment: the list marks the card **N notes to read**, and **Update now**, or the job, reads only those notes and adds what they say. A card with notes added has up to 60 facts instead of 40, and the facts it already had are not left out to make room for the new ones; if the new ones don't all fit, its first lines say how many were left out, and **Rewrite** chooses again among all its notes. If the card was edited by hand, only **Rewrite** reads them. The box **Propose «...» for the glossary, as another way of writing «...»**, off until you check it, sends the name of the candidate to **Proposed terms** (see *The context of the AI*), so that KNote knows both names are the same subject. The candidate leaves the list for good.
  - While you write the name of a card (**New card...**, **Accept...** and **Propose as knowledge card...**), KNote says if it looks like a card that exists: by its name, or because that card already reads half of the notes. It is only a warning: **Sinclair** and **Sinclair QL** can be two subjects.
  - **Open note** opens one of its notes, and **Open extraction** the extraction it was proposed from. In the web app the actions are also in the right click menu.
- **To review**, below the candidates, gathers what asks for the attention of who is responsible, one row per card and kind, with a line saying how many of each:
  - **Contradiction**: two notes of the card give different values for the same fact. **Open note #N** opens each note it cites. **Mark as reviewed** asks, optionally, why: it takes the contradiction out of the list while its notes don't change, marks it *(reviewed)* in the card and, with the why, adds a line with it at the end of **People's notes**, quoting the contradiction (the AI takes it into account the next time it writes the card).
  - **How to solve a contradiction**: open its notes and compare them. If one is wrong, correct that note: the next update of the card reads it again and the contradiction goes away. If both are right (an announcement and the date it happened, two editions…), say so in one of the notes or **Mark as reviewed** with the why. If it can't be known, **Mark as reviewed**: the card keeps it as a doubtful fact. Don't delete it from the text of the card: the card would become edited by hand and the notes would keep the error.
  - **Edited by hand**: KNote no longer writes the card on its own. **Rewrite** writes it again (see above); **Keep as edited** leaves it as the person left it (after asking): it leaves the list and the list of cards marks it **Edited by hand (kept)**. If somebody edits it again, it comes back here.
  - **Proposal to archive**: the notes of the card haven't changed for 12 months. **Archive** archives it (after asking); **Keep** keeps it active (after asking) and it isn't proposed again for 12 months.
  - **Open card** (or double click) opens the card. In the web app the actions are also in the right click menu.
- **Settings**: the **Language** of the cards (empty: the one of the notes), the **Words** of their current state (300 to 1,500) and the most notes a card reads (**Sources**, 5 to 40). **Save** keeps them.

### Large local models with Ollama

Writing a card, extracting knowledge or summarizing a long document makes the model read a lot of text. A model that doesn't fit whole in the graphics card's memory (for example, a 35B one with 16 GB) can spend more time reading than writing, because Ollama gives it the text in small pieces. A **variant** of the model that reads larger pieces makes it faster: in a laptop with a 16 GB RTX 5080 and 32 GB of RAM, the same card went from 5 min 28 s to 4 min 5 s. The variant is not another model: it uses the same files, without taking their disk space again, and it writes with the same quality. If the model fits whole in the graphics card, it isn't usually needed.

**Creating the variant.** With the model already downloaded (`ollama pull qwen4:35b-a3b`), save these lines in a text file called `Modelfile`, without an extension:

```
FROM qwen4:35b-a3b
PARAMETER num_batch 2048
PARAMETER num_ctx 32768
```

And run in its folder:

```powershell
ollama create qwen4-knote -f Modelfile
```

| Line | What it is |
|---|---|
| `FROM` | The model it starts from. |
| `num_batch` | How many tokens it reads at a time. A larger value reads faster, but needs more memory. It isn't in Ollama's documentation of this file: if a new version stops accepting it, reading will be slow again. |
| `num_ctx` | The context, in tokens, for the programs that don't ask for another one. KNote asks for the one in **Context size**. |

**Using it in KNote.** Add an AI provider (**Kind** **Chat**, **Provider** **Ollama**) with `qwen4-knote` in **Model** and `32768` in **Context size**; empty, these tasks use 16,384 tokens at most and make more calls. To make it the default model of a repository's tasks, choose it as **Recommended LLM** in **KNote Atlas → Repository models**: each computer or server that does those tasks needs the variant in its Ollama and its provider in KNote.

**Keeping it.** `ollama show qwen4-knote --parameters` shows its values. To change them, edit the file and run `ollama create` again with the same name; run it again too after updating the original model, because the variant stays with the previous one. `ollama rm qwen4-knote` deletes the variant and keeps the original.

**If the model doesn't start.** A model like this also needs a lot of the computer's memory. If it sometimes fails to load (in Windows, with `CUDA error` in `%LOCALAPPDATA%\Ollama\server.log`), close the programs you don't use, enlarge the Windows page file (for example, to 32 GB) or lower `num_batch` to `1024`.

### Chat room

The chat room lets the users of a KNote web server talk in **threads**: each thread is a conversation about one topic, and every user with the Staff role or a higher one in that server can read it, join it and write in it. The web app and the desktop app share the same chat room, the one of the web server: a message written in one appears at once in the other.

**Where threads are kept.** Each thread is a note of the web server's repository, of the note type **`@KNoteChatRoom`**, in the folder **KNote Chat Room**; the note type and the folder are created the first time the chat room is used. The note's topic is the thread's topic and its description is the conversation, in Markdown, with a hidden marker before each message (`<!-- knt-chat:message {...} -->`) that holds who wrote it and when. Whoever creates a thread, writes in it or sends an image to it gets a task in its note that links them to it: they are its participants. Each message is saved as soon as it is sent.

**Following threads.** While you are connected you *follow* the threads you take part in and the ones you open: their new messages arrive at once, and the ones of a thread you aren't looking at are counted as new in the threads list (the thread is shown in bold). The new messages of the threads you don't follow are counted too. **Stop following** stops receiving the messages of the thread shown until you open it again. The header of a thread shows who is in it now.

**Messages.** They are written in Markdown (bold, lists, code, links...): **Enter** sends the message and **Shift+Enter** starts a new line. For your safety, any HTML that a message contains is shown as text. Links open in your web browser.

**Finding a thread.** **Filter**, above the list, works as the one of the AI assistant's sessions: the threads with all the words in their title, or with their number (`#123`), and, with **Also in the messages**, in their messages and in the names of who wrote them, whether you follow the thread or not. The thread shown stays open even if the filter hides it, and the filter is cleared when you create a thread and when you close the chat room. If the web server has an older version of KNote, the desktop app filters only by title and tells you so.

**Images.** Paste an image into the message box or drop it (png, jpg, gif or webp, up to 5 MB) and it is sent to the thread shown. Each image is kept as a resource of the thread's note, in the resources folder of the web server (the same as the images of the notes, so the server needs its resources settings: `ResourcesContainer` and their folder and url), and is sent as a message. Click an image to see it at its size.

**The General thread.** A KntScript script that sends a message (`SendChatMessage`, or `SendMessage` of the chat controller) with no thread shown writes in the thread **General**, which is created when it doesn't exist.

**Privacy.** Threads are ordinary notes: anybody who can browse the **KNote Chat Room** folder of the server's repository can open them, and their images are served as files of the server, like the images of the notes. The chat room threads are left out when the AI assistant searches your notes.

### Chat room (desktop app)

**Signing in to the chat room's server.** The desktop app works with its own repositories, so it signs in once to the web server of the chat room: in **Options**, tab **Chat room**, enter the **chat hub url** (the address of the web server ending in `/chathub`, e.g. `https://server/KNote/chathub`), your **user name** and **password** in that server, and click **Sign in**. KNote checks them and connects to test them; then it keeps only the sign-in token the server gives (encrypted, like the other secrets of `KNoteData.config`) and forgets the password. **Accept** the options to keep it. The token lasts a year: if the server refuses it (it expired, your password or your role there changed...), sign in again. **Sign out** forgets it, and so does changing the url.

**A server with several repositories.** Each repository of the web server has its own chat room. If your user and password are valid in more than one, **Sign in** signs you in to all of them at once (one token for each one is kept, still without the password), and the status below lists them. The chat room is chosen in its window: the list **Chat room of the repository**, above the threads, connects to the chat room of another repository without asking for the password again; KNote remembers your choice. Only the chat room connected tells you about its new messages. These are repositories of the web server, not the ones linked in the desktop app. After upgrading the server to the version with several repositories, sign in again here once: the earlier tokens are refused.

**The window.** **Chat room ...** in the menu opens it. When the app starts, it connects in the background with the window hidden, and shows the window when somebody else writes in a thread you follow; closing the window only hides it. On the left, the conversation of the thread shown and, below it, the message box; on the right, the **Threads** list (**New**: the messages that arrived since you last saw it; **Activity**: its last message). **New thread** asks for its topic; **Stop following**, above the conversation, also shows who is in the thread now; **Image ...** chooses an image to send. The status bar shows the connection, your user and the server. The **Actions** menu repeats them: **Send** (`Ctrl+Enter`), **Send image ...**, **New thread ...**, **Stop following the thread** and **Reconnect**. KNote remembers the window's position and size, the width of the threads panel and the height of the message box.

**Images.** `Ctrl+V` in the message box sends the image of the clipboard (a screenshot, for example) or the image files copied in the file explorer; image files can also be dropped on the message box, or chosen with **Image ...**.

If the connection fails when the app starts, KNote tells you without interrupting and stops connecting at startup until you sign in again from **Options**.

### Chat room (web app)

**Chat room** in the side menu (Staff role or higher) opens the chat room page: the conversation of the thread shown on the left, with its participants and who is online now, and the **Threads** list on the right, with the new messages of each one. Drag the bar between them to resize them (the browser remembers it). The header shows the connection's state, **Stop following**, **New thread** and the button that opens the chat room in a new window.

The web app connects to the chat room when you sign in and leaves it when you sign out, so while it is open you are told about the new messages of the threads you follow, even on other pages. Images are pasted into the message box or dropped on the conversation; clicking one opens it in a new tab.

**In its own window.** The button that opens it in a new window moves the chat room, with the thread shown, to a window of its own, without the app's menus, so you can keep it next to your work; the main window goes back to Home. There is only one chat room window: opening it again brings it to the front. The main window keeps following your threads, so it still tells you about their new messages. If the browser blocks the window, allow pop-ups for the app's site.

### Home (web app)

Home is the first page of the web app, and it can be seen without signing in. Its header shows the repository's name, the same one as in the desktop app; on the other pages the top bar shows it after *KNote* (on a phone there is only room for *KNote*). Without signing in, it is the server's default repository; once you are signed in, the repository you chose (see *Signing in and repositories (web app)*).

Home shows the notes of the repository's **Home** folder, by priority and topic, 25 at most. A long description is shown up to its first 15 lines, fading out: **Show more** shows it whole and **Show less** shortens it again (and takes you back to its note if you had scrolled past it). When Home has folders inside, a panel at the right of the notes lists them after **Home**: choose one to see its notes, with the same order. Home remembers your choice while the app is open. On a phone the panel is a row above the notes.

Only the folders directly inside Home are listed there, and anybody can open them and their notes without signing in, like Home itself: keep there only what can be public.

The web server names a new database with the `Name` setting of its repository (see *Repositories of the web server (server configuration)*); the old `Alias` setting is still read.

### Notes lists (web app)

The **Tree panel**, **Notes filter** and **Quick search** pages show their notes in the same list, with the columns of the desktop app's notes list. It fills the window and loads more notes as you scroll; the total is shown above it. The **View options** menu of the page header groups the ways of looking at the notes: **View note**, **Show preview** / **Hide preview** and **Extended list** / **Compact list**. **Extended list** / **Compact list** switches between all the columns and the compact view (number, topic, priority and tags), which is the default; the choice applies to the three pages and the browser remembers it. The topic column keeps a minimum width: in a narrow window the list scrolls sideways. In the tree panel, the folders tree has its own scroll.

**Selecting and opening.** A click (also a right click) selects a note, which is highlighted; a double click or **Enter** edits it (users who can't edit view it). The arrows, **Page Up**, **Page Down**, **Home** and **End** move the selection. Coming back to the page (e.g. from the side menu), the list is where you left it, with the same note selected.

**Actions.** The **Edit note** and **Delete note** buttons of the page header, and **View note** in its **View options** menu, act on the selected note. A right click on a note, the context menu key or **Shift+F10** show its actions (**View**, **Edit**, **Delete**), and **Delete** deletes the selected note after confirming it. The notes of **Home** show their actions in a **⋮** menu. As in the desktop app, all the actions are always available: choosing one your role doesn't allow just tells you which role it takes. Creating, editing and deleting notes need the Staff role or a higher one.

**Folders.** In the **Tree panel**, the **Folder** menu of the page header creates a folder inside the selected one (**New folder**), edits or deletes the selected folder and reads the folders tree again (**Refresh tree**); a right click on a folder of the tree shows **Edit folder** and **Delete folder**. Managing folders needs the ProjectManager role or a higher one.

**Preview.** **Show preview** / **Hide preview**, in the **View options** menu, shows, at the right of the list, the note that is selected; it changes as you select another one, and shows the note's changes when it is saved in its window. The pane can be resized with the bar between it and the list. The choice applies to the three pages and the browser remembers it, as well as the sizes you give to the panes of each page.

**Note windows.** Viewing, editing or creating a note (**New note**) opens it in a window of its own, without the app's menus, so you can keep it next to the list; new windows open in cascade from the main one. Each note has one view window and one edit window: opening it again brings that window to the front. Each **New note** opens a new window, in the folder selected in the tree panel; once saved, it is that note's edit window. When a note is saved in its edit window, the lists, Home and the note's view window show it changed. The exit button of the edit window closes it, asking first if there are unsaved changes (as does closing the window). If the browser blocks the window, allow pop-ups for the app's site. The chat room and the AI assistant can also be opened in a window of their own (see their sections).

**Admin panel.** The lists of users, note types, trace note types and attributes work the same way: a click selects a row, the **Edit** and **Delete** buttons of the header act on it, a right click shows the same actions and a double click edits the item. The types of the system, and their attributes, are shown apart, with the check box below the list, and are only read (see *System types* in *Repositories*). Those lists sort by clicking their headers and scroll on their own. In **Folders management**, the header buttons edit or delete the selected folder; a right click on a folder shows the same actions and a double click edits it.

**Sorting.** Clicking a column header sorts the list by that column; a second click reverses the order and a third one goes back to the list's own order. In the tree panel each folder opens in its notes order, as in the desktop app: by note number, a fixed order, or, when the folder follows the last order used, the last one chosen in either app (sorting the folder's notes saves it). The notes order of a folder is set in its edit form (**Folders**), with the same options as in the desktop app.

**Coming back to the list.** After opening a note, the list is shown again as it was: the same folder, filter or search, the same order and position, with a mark on the left of the note you opened.

### Printing and exporting (web app)

The **Print/Export** menu of the **Tree panel**, **Notes filter** and **Quick search** pages has the same reports as the desktop app. They work on the whole list of the page (all its notes, not only the ones loaded on screen), in the order and with the columns it shows (compact or extended view). They need the Staff role or a higher one.

| Option | Result |
|---|---|
| **Print list ...** | The list as a table, in landscape, headed by the folder path or a summary of the search/filter. |
| **Print as book ...** | A book: a cover, a table of contents and one chapter per note, in the order of the list. The chapter title is the note's topic and its text the note's description. The table of contents links to the chapters but has no page numbers: the browser can't know them before printing. A book of more than 100 notes can take a long time to generate, so KNote asks first. |
| **Print note details ...** | Everything about the selected note, as saved: properties, description, attributes, resources (with a thumbnail of the images), tasks and trace notes. Available when a note is selected. |
| **Export to CSV ...** | The same content as the printed list, as a CSV file that the browser downloads. |

**Preview, printer and PDF.** Every print opens a preview in the app, which shows the report as soon as it is generated; closing it before cancels it (useful with a large book). **Print ...** opens the browser's print dialog for the report only: choose the printer, or *Save as PDF*. The running header and the page numbers are drawn by Edge and Chrome; other browsers may leave them out. The links of a report open in a new tab.

**Language and CSV files.** Dates and numbers are written as your browser's language writes them, and the CSV file uses its list separator (`;` in Spanish, for instance) and UTF-8 encoding, so Excel opens it directly. As in the desktop app, the proposed file name describes the folder, search or filter of the list, and a text that starts with `=`, `+`, `-` or `@` is written with a leading apostrophe.

### Note editor (web app)

A note is edited in its own window. Its header shows the note's number (*New* until it is saved) under its icon, and its topic and, below it, the full path of its folder, its type and its tags, with **Save and new**, **Save** and the button that closes the window (it asks first if there are unsaved changes).

A note opened to read (**View**, or a citation such as #123) has a window of its own too: its pencil button, to the left of the close button, opens the note's editor (Staff role or higher; otherwise a notice says which role is needed). Below the description, the reader (and the preview beside the notes lists) shows the note's number, its tags and its creation and modification dates in one line, or two when it doesn't fit.

- **Overview**: the topic and the description and, at the right, the note's details (folder, type, priority, tags) and its record (number, dates, status). The description is written in Markdown, with a toolbar for its formats (headings, bold, lists, tasks, links, images, tables...): each tool works on the selected text or lines, and clicking it again removes the format. `Ctrl+B`, `Ctrl+I` and `Ctrl+K` make bold, italics and a link; **Link** and **Image** write the link with its address selected, ready to type it (if the selection is an address, its text is selected instead). `Ctrl+Z` and **Undo** undo the tools too. Typing is as fast with a long note as with a short one. **Preview** shows it as it looks. The browser remembers which of the two you use.
- **Locked content**: the **Content** switch of the record locks the note's description: it is shown, not edited, until it is unlocked. The lock is saved with the note, and it is the same one the desktop app sets.
- **Attributes**: the fields of the note's type and the general ones; the required ones are marked with an asterisk.
- **Resources**: the note's files as cards. Click a resource to see it in the note's window, without leaving it: images (click the image to see it at its size), PDF, video, audio and text files; the other files open in a new tab of the main window. Any file can be edited (its description and its order, not the file itself), opened in a new tab, inserted in the description (where its cursor was, in a paragraph of its own; at the end if it wasn't used) or deleted. **Add resource** uploads a file: drop it on the box, paste it or click to choose it.
- **Tasks**: as in the desktop app, the list of tasks (by priority) and, beside it, the task selected: who it is for, its priority, dates and times, and its description shown as it looks (it may be long, with images). Drag the bar between them to resize them (the browser remembers it); in a narrow window the task goes below the list. A resolved task is marked as such, and its text reads as the others. **Add task**, **Edit** or a double click open the task: its topic, its user, its description (Markdown, with **Preview**), its planning and its progress. A new task is yours, after the others and started now; resolving a task without an end date sets it to now.

- **Alarms**: the note's alarms, the same ones as in the desktop app, by date: when each one is due, how often it repeats, how it is notified, for which user, whether it is activated and its comment. **Add alarm** opens a new one for you, now, notified as *Application info*; **Edit**, a double click or **Enter** open an alarm, and the delete button removes it (it asks first). In the alarm: its **Date and time**, **Repeat** (once, every day, week, month or year, or every few minutes, which asks for the minutes), **Activated** (a deactivated alarm is kept but never notified), **Notification**, **User** and **Comment**. The four notifications of the desktop app are there: the web app notifies *Application info* alarms (see *Alarms (web app)*), *Email* alarms are sent by the server when it has them on (see *E-mail alarms sent by the server (server configuration)*) or by the desktop app, and *Post-it* and *Run KntScript* alarms are only processed by the desktop app. An alarm is saved at once, without saving the note; the dialog stays open if the server refuses it.

- **Trace notes**: as in the desktop app, the relations of the note with other notes, in two lists: **Trace notes from** (other notes that lead to this one) and **Trace notes to** (other notes this one leads to). Each relation shows the other note (number, topic and tags), its type, its order and its weight. **Add** opens the relation: the other note, chosen with **Select** (a text search, or browsing the folders tree; the note itself can't be chosen), its **Type** (optional; the types are managed in the admin panel), **Order** and **Weight**; the dialog shows the direction of the relation. The same two notes can be traced only once in the same direction with the same type (with no type too). A relation is saved at once, without saving the note. **Edit**, the button that removes it (it asks first; the other note is not deleted) and the one that opens the other note in its own window are on each row; a double click also opens it. Below, the notes KNote suggests relating to it, with **Confirm ...** and **Dismiss** (see *Suggested by KNote* in *Search by meaning*). **Graph ...** draws the note and its relations (see *Graph of a note*).

A new note has to be saved before adding resources, tasks, alarms or trace notes to it, and deleting a resource, a task or an alarm asks first. The dialogs of the admin panel (users, folders, note types, trace note types, attributes) and the sign in and register ones follow the same style: labels above the fields, grouped in sections.

### Alarms (web app)

While you are signed in as Staff or higher, the web app checks your *Application info* alarms every minute (the server decides how often) and tells you when one is due: with a notice at the top right while the app is on screen (clicking it opens the note), or as a notification of your system while it is not, if you allowed it. Each alarm is notified once, in one place: if the desktop app or another tab of the web app gets it first, it is not notified again (another tab of the web app shows it in its panel too).

The notices stay in the **Alarms** panel, opened with the bell of the header, which shows how many there are, until you remove them: each one with the note's number and topic, the alarm's comment, when it was due and when you were told. Clicking the topic opens the note in its edit window; the **×** button removes a notice, and **Remove all** removes them all (it asks first). **Allow** asks the browser to let the web app show notifications of the system (once; if you blocked them, the panel says so and you can allow them again in the browser's settings for the site).

The notices are kept in this browser, one list for each repository and user, like the desktop app keeps the rows of its alarms panel in your user folder: they are shared by the tabs of the app, but not with another browser or computer. A notice of an alarm that was deleted, or changed to another user or another kind of notification, disappears the next time the app is opened. Only the main window checks the alarms, not the windows of the notes, the AI assistant or the chat room.

### Alarms calendar (web app)

**Alarms calendar**, in the side menu, shows the alarms of the notes in a calendar, to see them, not to change them (any user can open it). The toolbar chooses the view (**Day**, **Week** or **Month**) and moves it: the arrows go to the previous or next day, week or month, and **Today** comes back. Below, the filters: **User** (it starts with you; *All users* shows everyone's, also those without a user), **Periodicity**, **Notification** (several of each can be chosen; none, all of them) and **Include deactivated**. The line below the page's title says how many alarms and activations the period shown has. **Refresh** reads the period shown again, with the same view and filters; the calendar does it by itself when an alarm is saved or deleted, or a note is saved, in another window of the app in this browser (what is changed in another browser, or by another user, is seen with **Refresh**).

Each alarm is marked on the day and time it goes off, with the icon of its notification and the number and topic of its note. A periodic alarm is marked every time it goes off: its date is the next activation, and it repeats every day, week, month or year (or every few minutes) since its note was created; a *Once* alarm, only on its date. The next activation of an alarm is in bold with the main color, the ones already gone off are dimmed and a deactivated alarm (only shown with *Include deactivated*, on its date) is outlined; hovering an alarm says it in words. In the week and month views an alarm of every few minutes is shown once a day, saying how many times it goes off that day; the day view shows each one. Clicking the day number in the month view opens that day.

Click an alarm to see it at the right: when it goes off, its next activation, its periodicity, how it is notified, its user and its comment and, below, the topic and description of its note, with the buttons that open the note (Staff and higher can edit it, with its alarms). An alarm selected stays at the right with its new data when the calendar is read again, saying when it no longer goes off in the period shown; if it was deleted, the right side is cleared. Drag the bar between the calendar and the alarm to resize them (the browser remembers it, and the view chosen). In a narrow window the alarm goes below the calendar.

### Tasks panel (web app)

**Tasks panel**, in the side menu, shows the tasks of the notes from the point of view of the tasks: those of a period of time, in three columns, **Resolved**, **In progress** and **Pending**, with how many each one has. Any user can open it; it shows the tasks, it doesn't change them.

**The period.** **Days**, **Weeks** or **Months** and **Size** (how many of them; 3 at first) choose its length; it covers whole days, weeks from Monday to Sunday or whole months, centered on today (with an even size, the unit left over goes to the past). The double arrows move it as long as it is, the single arrows one day, week or month, **Today** brings it back, and **Go to** jumps to a date. Changing the unit or the size keeps the date it is centered on. The period shown is written between the arrows, with *Not including today* when it doesn't, and the line below the page's title says how many tasks of the filters are out of it. The browser remembers the unit and the size.

**Which tasks and in which column.** A task is in the period if its days, from its start to its end (or until today, while it is open), touch it. It is in its column as it was on the last day of the period or today, whichever comes first: **Pending** if it hadn't started yet, **Resolved** if it had ended, **In progress** otherwise. So a past period shows the state of then (a task resolved later is *In progress* there, and says so). A task is resolved when it has an end date; one marked as resolved without it, one with an end date not marked as resolved, one without start date (its creation date is used) or one that ends before it starts are shown as well, marked *Inconsistent data*. The tasks of the AI assistant sessions and of the chat room threads are never shown. Pending and in progress tasks are listed by start (the oldest first) and resolved ones by end (the latest first); each column shows 40 and **Load more** the next ones.

**The cards** show the note (number, type and topic), the task's topic, its dates, its user and its indicators: how long it has been open, how long it took or when it starts and, only if it has an expected end date, how late it is or its deviation from it (a task without expected dates is never late).

**The filters**: **Note type**, **User** (it starts with you; *All users* shows everyone's), **Note tags** (words separated with spaces or commas: the tasks of notes with any of them), **Search** (in the task's topic and description and in the note's topic; a number, or `#` and a number, is a note's number) and the folder of the note (with its subfolders). **Clear filters** brings them back. A period without tasks says so, with **Go to today** and **Go to the nearest task**; when no task matches the filters, **Show every user's tasks** drops the user filter.

Click a task to see it at the right: its column, topic and note, why its data is inconsistent (if it is), its real and expected dates, how long it has been open or took, its delay or deviation, its priority and times, a bar with its days against the period shown (and today), its description and, below, the topic and description of its note, with the buttons that open the note (Staff and higher can edit it, with its tasks). A task selected stays at the right, with its new data, when the period changes or the panel is read again, saying when it is no longer in it; if it was deleted, the right side is cleared. **Refresh**, next to **Go to**, reads the panel again as it is: the same period and filters, the task selected, and as many tasks in each column as it shows (also those of **Load more**). The panel does it by itself when a task is saved or deleted, or a note is saved, in another window of the app in this browser (what is changed in another browser, or by another user, is seen with **Refresh**). In a narrow window one column is shown at a time (the buttons above choose it) and the task goes below.

### Appearance (web app)

The palette button in the top bar of the web app opens the **Appearance** panel, where you choose the **theme** (Software, Standard, Material, Humanistic or Default), the **mode** (light or dark), the style of the **Home header** (*Soft*, a light tint of the theme's color, or *Ink*, dark) and **high contrast (WCAG)**, which makes text and borders easier to tell apart. Changes apply at once. There you also choose the **language** (see *Language of the interface*). The sun / moon button next to it switches between light and dark directly. Your browser remembers the choice (in cookies), so each browser keeps its own.

The button with three lines at the left of the top bar switches the side menu between its icons with their names and only the icons, a narrow bar that leaves more room for the page; with only the icons, each one shows its name when the mouse is over it. The browser remembers the choice; until you make one, a phone shows only the icons.

### Signing in and repositories (web app)

A web server can serve several repositories. You work in one of them at a time, chosen when you sign in, and you see the repositories where your user exists with the same password.

- **Signing in.** Write your user name and password. If they are valid in only one repository, you are in. If they are valid in several, KNote asks you which one (**Choose a repository**). Nobody sees the list of repositories without signing in.
- **Changing repository.** **Change repository**, in your user menu, asks for your password again and lets you choose another repository; the app goes back to Home in it. The footer and the top bar show the repository you are in.
- **Note windows.** A note, AI assistant or chat room window that is open stays in the repository it was opened in, even if you change repository in the main window: a notice at its top says so, so you can save what you are doing and close it. Your other tabs of the app follow the change.
- **Registering.** A new user registers in the server's default repository. An Admin adds users to the repository of their session (**Admin panel → Users**).

### Your account (web app)

Once you are signed in, your user name in the top bar opens your menu (on a phone, only its icon is shown):

- **My profile**: your full name and e-mail, in the repository you are in. Only an Admin can change your user name. Changing the e-mail asks for your current password.
- **Change password**: your current password and the new one, twice (at least 8 characters, not your user name). As in the desktop app, it changes in the repository you are in and in the other repositories of the server where your current password signs you in; KNote tells you where it changed. Your sessions in other browsers and devices are closed; the one you are using goes on.
- **Change repository**: see *Signing in and repositories (web app)*.
- **Sign out**.

**Forgot your password?** The sign-in dialog has that link: write your user name or your e-mail and click **Send link**. If there is such a user with an e-mail, the server sends it a link to set a new password. The new password is set in every repository of the server where you have that same user and e-mail (the message says which ones), so the same credentials open all of them again; an account with the same user name and another e-mail gets its own link at its own address. The answer is the same either way, so nobody can find out who is registered. The link works once, for 30 minutes by default, and opens the **Set a new password** page, which sets the password, closes your other sessions and signs you in (choosing the repository, if there are several). The server must be configured for it (see *Password reset by e-mail (server configuration)*); otherwise the dialog says it isn't available. An Admin can also set a user's password: **Admin panel → Users**, edit the user, **Set password** (that user's sessions are closed too).

**Sessions.** A session lasts a year, unless your password changes. When the server refuses yours, the web app signs you out and tells you; if you changed the password in another window of the app, this one goes on with the new session. After upgrading the server to the version with several repositories, everybody signs in once again: the sessions of earlier versions are refused (in the desktop app, sign in again to the chat room in **Options**).

**Too many attempts.** The server limits, per address, the sign-in attempts (10 per minute) and the password reset requests (10 per hour); past that, it asks you to try again later.

### AI Assistant (web app)

**AI Assistant** in the side menu (Staff role or higher) opens the web version of the assistant. Its header shows the list of AI models (configured in the server, see below), the **New conversation** button and the one that opens the assistant in a new window; the **Sessions** panel on the right lists your sessions, as in the desktop app (see *AI assistant sessions*), and the session you are in shows the tokens of its conversation. Drag the bar between the conversation and the question box to make the box taller or shorter.

Write a question in the box at the bottom and click the send button (or press `Ctrl+Enter`). The answer appears as it is written; while it arrives you can stop it with the stop button, and then the question goes back to the box. An answer that fails or that you stop is not part of the conversation and is not saved.

An empty conversation starts with what the assistant can do in it, with examples to try, as in the desktop app (see *What it can do* in *AI assistant (desktop app)*): clicking one puts it in the question box. **What can it do, and what not?**, below them, or the help button of the header at any moment, opens the whole guide. If the server has no AI provider configured, the conversation says so instead of the examples: the assistant can't answer until one is added.

The assistant can search your notes and create tasks, as in the desktop app. A note it creates is saved in the repository's home folder: KNote tells you, and the chat shows a link that opens it in its edit window.

Changing the AI model of a conversation that has already started begins a new conversation (KNote asks first). For your safety, any HTML that an answer contains is shown as text, never as part of the page.

**In its own window.** The button that opens it in a new window moves the assistant, with the session you are in, to a window of its own, without the app's menus; the main window goes back to Home. It can't be used while an answer is arriving. There is only one assistant window: opening it again brings it to the front. Closing that window while an answer is arriving, or when the conversation could not be saved, asks first.

### KNote Local (the web app in your computer)

KNote Local is the web app running entirely in your computer, without internet, on Windows, macOS and Linux: the same server and the same app, listening only at `http://127.0.0.1`, started by KNote's launcher. Its guide, from installing it to its settings, is [KNoteLocal.md](KNoteLocal.md).

In KNote Local the **Admin panel** has one more tab, **This computer**, for an Admin and only from the computer itself:

- **Repositories**: **New repository** (an empty SQLite database in the data folder), **Link existing database** (a SQLite database of the computer, for example the desktop app's: both apps can use it at the same time), **Link SQL Server**, and in each row **Rename**, **Make default** (the repository of the sign-ups and of the visitors) and **Unlink** (it is only removed from the list: the database is never deleted). The changes apply at once.
- **AI providers** of the assistant (**Kind** **Chat**; the first one is the default) and of the search by meaning (**Kind** **Embeddings**), with their API keys kept encrypted and never shown again (empty keeps the saved one; the web search key of an Ollama provider can also be removed), and **Test** to check each one.
- **E-mail**: the SMTP account the *Email* alarms are sent from. The alarms themselves are turned on in each repository, in **Background jobs → Scheduled → Settings ...** (off by default; if you turn them on, uncheck **Process Email alarms** in the desktop app's options).
- **Local server**: its address, data folder and version, its **Port** (applies the next time it starts), **Background work on this computer** (on by default, see *Background jobs*) and **Stop local server**.

To sign in to a desktop app's database you need a password: if you sign in to the desktop app with your Windows account, set one there first (**Tools → User → Change password ...**).

### Repositories of the web server (server configuration)

A web server with one repository configures it in the `RepositoryRef` section, as always. For several, use the `Repositories` list instead (it takes precedence when it isn't empty), with the same fields and `IsDefault` for the default repository (the one of Home without signing in and of new registrations; without it, the first one):

```json
"Repositories": [
  { "Name": "Work", "Orm": "EntityFramework", "Provider": "Microsoft.Data.SqlClient", "ConnectionString": "...",
    "ResourcesContainer": "NotesResources", "ResourcesContainerRootPath": "", "ResourcesContainerRootUrl": "", "IsDefault": true },
  { "Name": "Personal", "Orm": "Dapper", "Provider": "Microsoft.Data.Sqlite", "ConnectionString": "Data Source=D:\\KNote\\Personal.db",
    "ResourcesContainer": "NotesResources", "ResourcesContainerRootPath": "D:\\KNote\\PersonalResources", "ResourcesContainerRootUrl": "/PersonalResources" }
]
```

Keep the connection strings in the server's user secrets or in environment variables (`Repositories__0__ConnectionString`...). Each repository needs its own resources folder and url: only one of them can leave them empty (the server's own folder and address). When the server starts, it opens every repository; one that can't be opened, a copy of another database (same identifier, as in the desktop app) or one that would share the resources of another is left out, and the server log says why.

### AI providers of the web app (server configuration)

The AI models offered by the web app are configured in the server, in the `ai` section of `appsettings.json`, with the same fields as the AI providers of the desktop app:

```json
"ai": {
  "providers": [
    { "alias": "OpenAI gpt-4o-mini", "provider": "OpenAI", "model": "gpt-4o-mini", "apiKey": "" },
    { "alias": "Anthropic Claude Haiku 4.5", "provider": "Anthropic", "model": "claude-haiku-4-5", "apiKey": "" },
    { "alias": "Ollama llama3.1", "provider": "Ollama", "model": "llama3.1", "host": "http://localhost:11434" }
  ]
}
```

| Field | Meaning |
|---|---|
| `alias` | The name shown in the list. |
| `provider` | `OpenAI`, `Anthropic` or `Ollama`. |
| `model` | The model of that provider. |
| `apiKey` | The API key (OpenAI and Anthropic). Leave it empty in `appsettings.json`: see below. |
| `host` | The address of the Ollama server (Ollama only). |
| `webSearchApiKey` | Optional, Ollama chat models only: the API key of an ollama.com account, so that the assistant can search the Internet. A secret, like `apiKey`. |
| `kind` | `Chat` (the default) for the models of the assistant, or `Embeddings` for the models of the search by meaning (Ollama and OpenAI only; see *Search by meaning (KNote Atlas)*). |
| `contextWindow` | Optional, Ollama chat models only: the context size in tokens (empty: the model's own; see *Large local models with Ollama*). |

The first valid provider is the default one (of the `Chat` kind: the `Embeddings` ones are not offered to the assistant). A provider whose configuration is not valid is left out (the server log says why). An embedding model is added the same way:

```json
{ "alias": "Ollama qwen3-embedding", "provider": "Ollama", "kind": "Embeddings", "model": "qwen3-embedding:0.6b", "host": "http://localhost:11434" }
```

**API keys.** Never write them in `appsettings.json`. In development, keep them in the server's user secrets, by the position of the provider in the list (`ai:providers:0:apiKey`, `ai:providers:1:apiKey`...):

```powershell
dotnet user-secrets set "ai:providers:0:apiKey" "sk-..." --project Server/KNote.Server.csproj
```

The same for the web search key of Ollama (`ai:providers:2:webSearchApiKey`). In a server, use environment variables (`ai__providers__0__apiKey`) or your hosting's secret store. If a key is empty, the server uses the `OPENAI_API_KEY` or `ANTHROPIC_API_KEY` environment variable. The keys never reach the browser: the web app only receives the alias, provider and model of each one.

### Password reset by e-mail (server configuration)

*Forgot your password?* of the web app sends the links through an SMTP account of the server. It is configured in three sections; as with the API keys, keep the password in the server's user secrets or in environment variables (`Email__Password`), never in `appsettings.json`:

```json
"PasswordReset:PublicBaseUrl": "https://myserver/KNote/",
"PasswordReset:LinkMinutes": "30",
"Email:Host": "smtp.gmail.com",
"Email:Port": "587",
"Email:EnableSsl": "true",
"Email:FromAddress": "myaccount@gmail.com",
"Email:FromDisplayName": "KNote",
"Email:Username": "myaccount@gmail.com",
"Email:Password": "...",
"RateLimits:SignInPerMinute": "10",
"RateLimits:PasswordResetPerHour": "10"
```

| Setting | Meaning |
|---|---|
| `PasswordReset:PublicBaseUrl` | The address of the web app as its users open it, ending in `/KNote/`: the links point there. It is never taken from the request, whose host can be forged. |
| `PasswordReset:LinkMinutes` | How long a link works (5 minutes to a day; 30 by default). |
| `Email:*` | The SMTP account. Without `Username`, `FromAddress` is used to authenticate. |
| `RateLimits:*` | Attempts per client address. Behind a reverse proxy all the clients share its address. |

Without `PublicBaseUrl`, `Email:Host` or `Email:FromAddress`, password reset by e-mail is off. A link that can't be sent is written in the server log.

**Gmail.** Gmail doesn't accept the account's password: turn on 2-Step Verification in your Google account, create an *app password* at <https://myaccount.google.com/apppasswords> and use its 16 letters, without spaces, as `Email:Password`. `FromAddress` must be the account's address. Changing the Google password revokes the app passwords. The same app password works in the desktop app (**Options → Email**).

### E-mail alarms sent by the server

The web server can send the *Email* alarms of every user of a repository, without anybody having the desktop app or the web app open. They are turned on in each repository and are off by default, as the desktop app sends them too: an Admin opens **Background jobs** (the icon at the top) → **Scheduled** → **Settings ...**, turns on **Email alarms** and chooses how often the server looks for the ones that are due (every minute by default). If several servers use the same repository, only one of them sends its alarms: **Handled by** says which.

Earlier versions turned them on in the server's configuration, with `Alarms:Email:Enabled` and `Alarms:Email:IntervalSeconds`. Those settings are no longer used (the server writes a warning in its log if it finds them): turn the alarms on in each repository.

The only setting of the alarms that stays in the server's configuration is how often the web app checks the *Application info* alarms of its user:

```json
"Alarms:AppInfoCheckSeconds": "60"
```

| Setting | Meaning |
|---|---|
| `Alarms:AppInfoCheckSeconds` | How often the web app checks the *Application info* alarms of its user (15 seconds to an hour; 60 by default). |

The e-mails go through the server's SMTP account (the `Email:*` section of *Password reset by e-mail*; without `Email:Host` or `Email:FromAddress` none is sent, and **Scheduled** says so) to the e-mail of each alarm's user, with the note's topic as subject and the alarm's comment and the note's description as text, as the desktop app sends them. If the SMTP server fails, the alarm is sent again the next time; if the user has no e-mail, the failure is written in the alarm's comment. Alarm times are the server's local time.

When the server sends them, uncheck **Process Email alarms** in the options of the desktop app (**Options → Email**) on every computer: each alarm is sent only once anyway (by whoever gets it first), but this way they all go out from the server's account.

(This program is under construction and the documentation isn't ready yet. Thanks for your patience!)