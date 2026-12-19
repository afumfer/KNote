namespace KNote.ClientWin.Views
{
    partial class KNoteManagementForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(KNoteManagementForm));
            menuManagement = new MenuStrip();
            menuFile = new ToolStripMenuItem();
            menuRepositories = new ToolStripMenuItem();
            menuCreateRepository = new ToolStripMenuItem();
            menuManagementRepository = new ToolStripMenuItem();
            menuAddRepositoryLink = new ToolStripMenuItem();
            menuRemoveRepositoryLink = new ToolStripMenuItem();
            toolMenuIRepositoryS1 = new ToolStripSeparator();
            menuRefreshTreeFolders = new ToolStripMenuItem();
            toolMenuIRepositoryS2 = new ToolStripSeparator();
            menuImportData = new ToolStripMenuItem();
            menuFolders = new ToolStripMenuItem();
            menuNewFolder = new ToolStripMenuItem();
            menuEditFolder = new ToolStripMenuItem();
            menuDeleteFolder = new ToolStripMenuItem();
            menuFileS1 = new ToolStripSeparator();
            menuPrint = new ToolStripMenuItem();
            menuPrintNotesList = new ToolStripMenuItem();
            menuPrintNotesBook = new ToolStripMenuItem();
            menuExportNotesListCsv = new ToolStripMenuItem();
            menuPrintSelectedNote = new ToolStripMenuItem();
            menuFileS3 = new ToolStripSeparator();
            menuHide = new ToolStripMenuItem();
            menuFilesS2 = new ToolStripSeparator();
            menuExit = new ToolStripMenuItem();
            menuEdit = new ToolStripMenuItem();
            menuNewNote = new ToolStripMenuItem();
            menuNewNoteAsPostIt = new ToolStripMenuItem();
            menuEditNote = new ToolStripMenuItem();
            menuEditNoteAsPostIt = new ToolStripMenuItem();
            menuDeleteNote = new ToolStripMenuItem();
            menuEditS1 = new ToolStripSeparator();
            menuMoveSelectedNotes = new ToolStripMenuItem();
            menuRefreshNotesList = new ToolStripMenuItem();
            menuEditS2 = new ToolStripSeparator();
            menuAddTags = new ToolStripMenuItem();
            menuRemoveTags = new ToolStripMenuItem();
            menuTraceSelectedNotesTo = new ToolStripMenuItem();
            menuTraceSelectedNotesFrom = new ToolStripMenuItem();
            menuEditS3 = new ToolStripSeparator();
            menuMoreOptions = new ToolStripMenuItem();
            menuExecuteCode = new ToolStripMenuItem();
            menuView = new ToolStripMenuItem();
            menuFoldersExplorer = new ToolStripMenuItem();
            menuSearchPanel = new ToolStripMenuItem();
            menuViewS1 = new ToolStripSeparator();
            menuVerticalPanelForNotes = new ToolStripMenuItem();
            menuHeaderPanelVisible = new ToolStripMenuItem();
            menuToolbarVisible = new ToolStripMenuItem();
            menuMainVisible = new ToolStripMenuItem();
            menuCompactViewNotesList = new ToolStripMenuItem();
            menuViewS2 = new ToolStripSeparator();
            menuListFilterVisible = new ToolStripMenuItem();
            menuViewS3 = new ToolStripSeparator();
            menuDarkMode = new ToolStripMenuItem();
            menuTools = new ToolStripMenuItem();
            menuKntScriptConsole = new ToolStripMenuItem();
            menuChat = new ToolStripMenuItem();
            menuAIAssistant = new ToolStripMenuItem();
            menuAtlas = new ToolStripMenuItem();
            menuAppInfoAlarms = new ToolStripMenuItem();
            menuAIProviders = new ToolStripMenuItem();
            menuCOMPortServer = new ToolStripMenuItem();
            menuKNoteLab = new ToolStripMenuItem();
            menuToolsS2 = new ToolStripSeparator();
            menuOptions = new ToolStripMenuItem();
            menuToolsS3 = new ToolStripSeparator();
            menuUser = new ToolStripMenuItem();
            menuUserProfile = new ToolStripMenuItem();
            menuChangePassword = new ToolStripMenuItem();
            menuHelp = new ToolStripMenuItem();
            menuHelpDoc = new ToolStripMenuItem();
            menuAbout = new ToolStripMenuItem();
            statusBarManagement = new StatusStrip();
            statusLabel2 = new ToolStripStatusLabel();
            statusLabelMenuHint = new ToolStripStatusLabel();
            progressBar = new ToolStripProgressBar();
            statusLabelUser = new ToolStripStatusLabel();
            toolBarManagement = new ToolStrip();
            toolNewNote = new ToolStripButton();
            toolEditNote = new ToolStripButton();
            toolDeleteNote = new ToolStripButton();
            toolStripSeparator1 = new ToolStripSeparator();
            toolPrintNotesList = new ToolStripButton();
            toolStripSeparator2 = new ToolStripSeparator();
            toolAIAssistant = new ToolStripButton();
            toolAtlas = new ToolStripButton();
            toolStripSeparator3 = new ToolStripSeparator();
            toolConfiguration = new ToolStripButton();
            panelSupManagement = new Panel();
            labelReResources = new Label();
            labelRepAliasCon = new Label();
            labelFolderDetail = new Label();
            labelFolder = new Label();
            pictureBoxFolder = new PictureBox();
            splitContainer1 = new SplitContainer();
            tabExplorers = new KNote.ClientWin.Utils.FlushTabControl();
            tabTreeFolders = new TabPage();
            tabSearch = new TabPage();
            imageTabExplorer = new ImageList(components);
            splitContainer2 = new SplitContainer();
            menuExecuteCodeInNewTask = new ToolStripMenuItem();
            menuExecuteCodeStdOutConsole = new ToolStripMenuItem();
            panelSearchToggle = new Panel();
            buttonQuickSearchMode = new Button();
            buttonFilterMode = new Button();
            panelSearchContent = new Panel();
            menuManagement.SuspendLayout();
            statusBarManagement.SuspendLayout();
            toolBarManagement.SuspendLayout();
            panelSupManagement.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBoxFolder).BeginInit();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            tabExplorers.SuspendLayout();
            tabSearch.SuspendLayout();
            panelSearchToggle.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer2).BeginInit();
            splitContainer2.SuspendLayout();
            SuspendLayout();
            // 
            // menuManagement
            // 
            menuManagement.Items.AddRange(new ToolStripItem[] { menuFile, menuEdit, menuView, menuTools, menuHelp });
            menuManagement.Location = new Point(0, 0);
            menuManagement.Name = "menuManagement";
            menuManagement.Padding = new Padding(7, 2, 0, 2);
            menuManagement.Size = new Size(1014, 24);
            menuManagement.TabIndex = 2;
            menuManagement.Text = "KNote menu management";
            // 
            // menuFile
            // 
            menuFile.DropDownItems.AddRange(new ToolStripItem[] { menuRepositories, menuFolders, menuFileS1, menuPrint, menuExportNotesListCsv, menuFileS3, menuHide, menuFilesS2, menuExit });
            menuFile.Name = "menuFile";
            menuFile.Size = new Size(37, 20);
            menuFile.Text = "&File";
            // 
            // menuRepositories
            // 
            menuRepositories.DropDownItems.AddRange(new ToolStripItem[] { menuCreateRepository, menuManagementRepository, menuAddRepositoryLink, menuRemoveRepositoryLink, toolMenuIRepositoryS1, menuRefreshTreeFolders, toolMenuIRepositoryS2, menuImportData });
            menuRepositories.Name = "menuRepositories";
            menuRepositories.Size = new Size(203, 22);
            menuRepositories.Text = "&Repositories";
            // 
            // menuCreateRepository
            // 
            menuCreateRepository.Name = "menuCreateRepository";
            menuCreateRepository.Size = new Size(282, 22);
            menuCreateRepository.Text = "Create new repository ,,,";
            menuCreateRepository.Click += menu_Click;
            // 
            // menuManagementRepository
            // 
            menuManagementRepository.Name = "menuManagementRepository";
            menuManagementRepository.Size = new Size(282, 22);
            menuManagementRepository.Text = "Edit repository properties ...";
            menuManagementRepository.Click += menu_Click;
            // 
            // menuAddRepositoryLink
            // 
            menuAddRepositoryLink.Name = "menuAddRepositoryLink";
            menuAddRepositoryLink.Size = new Size(282, 22);
            menuAddRepositoryLink.Text = "Add link to an existing repository ...";
            menuAddRepositoryLink.Click += menu_Click;
            // 
            // menuRemoveRepositoryLink
            // 
            menuRemoveRepositoryLink.Name = "menuRemoveRepositoryLink";
            menuRemoveRepositoryLink.Size = new Size(282, 22);
            menuRemoveRepositoryLink.Text = "Remove link from selected repository ...";
            menuRemoveRepositoryLink.Click += menu_Click;
            // 
            // toolMenuIRepositoryS1
            // 
            toolMenuIRepositoryS1.Name = "toolMenuIRepositoryS1";
            toolMenuIRepositoryS1.Size = new Size(279, 6);
            // 
            // menuRefreshTreeFolders
            // 
            menuRefreshTreeFolders.Name = "menuRefreshTreeFolders";
            menuRefreshTreeFolders.Size = new Size(282, 22);
            menuRefreshTreeFolders.Text = "Refresh repositories and folders tree";
            menuRefreshTreeFolders.Click += menu_Click;
            // 
            // toolMenuIRepositoryS2
            // 
            toolMenuIRepositoryS2.Name = "toolMenuIRepositoryS2";
            toolMenuIRepositoryS2.Size = new Size(279, 6);
            toolMenuIRepositoryS2.Visible = false;
            // 
            // menuImportData
            // 
            menuImportData.Name = "menuImportData";
            menuImportData.Size = new Size(282, 22);
            menuImportData.Text = "Import data ...";
            menuImportData.Visible = false;
            menuImportData.Click += menu_Click;
            // 
            // menuFolders
            // 
            menuFolders.DropDownItems.AddRange(new ToolStripItem[] { menuNewFolder, menuEditFolder, menuDeleteFolder });
            menuFolders.Name = "menuFolders";
            menuFolders.Size = new Size(203, 22);
            menuFolders.Text = "&Folders";
            // 
            // menuNewFolder
            // 
            menuNewFolder.Name = "menuNewFolder";
            menuNewFolder.Size = new Size(179, 22);
            menuNewFolder.Text = "Create new folder ...";
            menuNewFolder.Click += menu_Click;
            // 
            // menuEditFolder
            // 
            menuEditFolder.Name = "menuEditFolder";
            menuEditFolder.Size = new Size(179, 22);
            menuEditFolder.Text = "&Edit folder ...";
            menuEditFolder.Click += menu_Click;
            // 
            // menuDeleteFolder
            // 
            menuDeleteFolder.Name = "menuDeleteFolder";
            menuDeleteFolder.Size = new Size(179, 22);
            menuDeleteFolder.Text = "Delete folder ...";
            menuDeleteFolder.Click += menu_Click;
            // 
            // menuFileS1
            // 
            menuFileS1.Name = "menuFileS1";
            menuFileS1.Size = new Size(200, 6);
            //
            // menuPrint
            //
            menuPrint.DropDownItems.AddRange(new ToolStripItem[] { menuPrintNotesList, menuPrintNotesBook, menuPrintSelectedNote });
            menuPrint.Name = "menuPrint";
            menuPrint.Size = new Size(203, 22);
            menuPrint.Text = "&Print";
            //
            // menuPrintNotesList
            //
            menuPrintNotesList.Name = "menuPrintNotesList";
            menuPrintNotesList.Size = new Size(203, 22);
            menuPrintNotesList.Text = "Notes &list ...";
            menuPrintNotesList.Click += menu_Click;
            //
            // menuPrintNotesBook
            //
            menuPrintNotesBook.Name = "menuPrintNotesBook";
            menuPrintNotesBook.Size = new Size(203, 22);
            menuPrintNotesBook.Text = "Notes list as &book ...";
            menuPrintNotesBook.Click += menu_Click;
            // 
            // menuExportNotesListCsv
            // 
            menuExportNotesListCsv.Name = "menuExportNotesListCsv";
            menuExportNotesListCsv.Size = new Size(203, 22);
            menuExportNotesListCsv.Text = "E&xport notes list to CSV ...";
            menuExportNotesListCsv.Click += menu_Click;
            // 
            // menuPrintSelectedNote
            // 
            menuPrintSelectedNote.Name = "menuPrintSelectedNote";
            menuPrintSelectedNote.Size = new Size(203, 22);
            menuPrintSelectedNote.Text = "&Selected note details ...";
            menuPrintSelectedNote.Click += menu_Click;
            // 
            // menuFileS3
            // 
            menuFileS3.Name = "menuFileS3";
            menuFileS3.Size = new Size(200, 6);
            // 
            // menuHide
            // 
            menuHide.Name = "menuHide";
            menuHide.Size = new Size(203, 22);
            menuHide.Text = "&Hide KNote management";
            menuHide.Click += menu_Click;
            // 
            // menuFilesS2
            // 
            menuFilesS2.Name = "menuFilesS2";
            menuFilesS2.Size = new Size(200, 6);
            // 
            // menuExit
            // 
            menuExit.Name = "menuExit";
            menuExit.ShortcutKeys = Keys.Control | Keys.Shift | Keys.Q;
            menuExit.Size = new Size(203, 22);
            menuExit.Text = "&Exit";
            menuExit.Click += menu_Click;
            // 
            // menuEdit
            // 
            menuEdit.DropDownItems.AddRange(new ToolStripItem[] { menuNewNote, menuNewNoteAsPostIt, menuEditNote, menuEditNoteAsPostIt, menuDeleteNote, menuEditS1, menuMoveSelectedNotes, menuRefreshNotesList, menuEditS2, menuAddTags, menuRemoveTags, menuTraceSelectedNotesTo, menuTraceSelectedNotesFrom, menuEditS3, menuMoreOptions });
            menuEdit.Name = "menuEdit";
            menuEdit.Size = new Size(39, 20);
            menuEdit.Text = "&Edit";
            // 
            // menuNewNote
            // 
            menuNewNote.Name = "menuNewNote";
            menuNewNote.ShortcutKeys = Keys.F2;
            menuNewNote.Size = new Size(261, 22);
            menuNewNote.Text = "&New note";
            menuNewNote.Click += menu_Click;
            // 
            // menuNewNoteAsPostIt
            // 
            menuNewNoteAsPostIt.Name = "menuNewNoteAsPostIt";
            menuNewNoteAsPostIt.Size = new Size(261, 22);
            menuNewNoteAsPostIt.Text = "New note as &PostIt";
            menuNewNoteAsPostIt.Click += menu_Click;
            // 
            // menuEditNote
            // 
            menuEditNote.Name = "menuEditNote";
            menuEditNote.ShortcutKeys = Keys.F3;
            menuEditNote.Size = new Size(261, 22);
            menuEditNote.Text = "&Edit note";
            menuEditNote.Click += menu_Click;
            // 
            // menuEditNoteAsPostIt
            // 
            menuEditNoteAsPostIt.Name = "menuEditNoteAsPostIt";
            menuEditNoteAsPostIt.ShortcutKeys = Keys.F4;
            menuEditNoteAsPostIt.Size = new Size(261, 22);
            menuEditNoteAsPostIt.Text = "Edit note as PostI&t";
            menuEditNoteAsPostIt.Click += menu_Click;
            // 
            // menuDeleteNote
            // 
            menuDeleteNote.Name = "menuDeleteNote";
            menuDeleteNote.Size = new Size(261, 22);
            menuDeleteNote.Text = "&Delete note";
            menuDeleteNote.Click += menu_Click;
            // 
            // menuEditS1
            // 
            menuEditS1.Name = "menuEditS1";
            menuEditS1.Size = new Size(258, 6);
            // 
            // menuMoveSelectedNotes
            // 
            menuMoveSelectedNotes.Name = "menuMoveSelectedNotes";
            menuMoveSelectedNotes.Size = new Size(261, 22);
            menuMoveSelectedNotes.Text = "&Move selected notes ...";
            menuMoveSelectedNotes.Click += menu_Click;
            // 
            // menuRefreshNotesList
            // 
            menuRefreshNotesList.Name = "menuRefreshNotesList";
            menuRefreshNotesList.ShortcutKeys = Keys.Control | Keys.R;
            menuRefreshNotesList.Size = new Size(261, 22);
            menuRefreshNotesList.Text = "&Refresh notes list";
            menuRefreshNotesList.Click += menu_Click;
            // 
            // menuEditS2
            // 
            menuEditS2.Name = "menuEditS2";
            menuEditS2.Size = new Size(258, 6);
            // 
            // menuAddTags
            // 
            menuAddTags.Name = "menuAddTags";
            menuAddTags.Size = new Size(261, 22);
            menuAddTags.Text = "Add tags to selected notes ...";
            menuAddTags.Click += menu_Click;
            // 
            // menuRemoveTags
            // 
            menuRemoveTags.Name = "menuRemoveTags";
            menuRemoveTags.Size = new Size(261, 22);
            menuRemoveTags.Text = "Remove tags from selected notes ...";
            menuRemoveTags.Click += menu_Click;
            //
            // menuTraceSelectedNotesTo
            //
            menuTraceSelectedNotesTo.Name = "menuTraceSelectedNotesTo";
            menuTraceSelectedNotesTo.Size = new Size(261, 22);
            menuTraceSelectedNotesTo.Text = "Trace selected notes to ...";
            menuTraceSelectedNotesTo.Click += menu_Click;
            //
            // menuTraceSelectedNotesFrom
            //
            menuTraceSelectedNotesFrom.Name = "menuTraceSelectedNotesFrom";
            menuTraceSelectedNotesFrom.Size = new Size(261, 22);
            menuTraceSelectedNotesFrom.Text = "Trace selected notes from ...";
            menuTraceSelectedNotesFrom.Click += menu_Click;
            //
            // menuEditS3
            // 
            menuEditS3.Name = "menuEditS3";
            menuEditS3.Size = new Size(258, 6);
            // 
            // menuMoreOptions
            // 
            menuMoreOptions.DropDownItems.AddRange(new ToolStripItem[] { menuExecuteCode, menuExecuteCodeInNewTask, menuExecuteCodeStdOutConsole });
            menuMoreOptions.Name = "menuMoreOptions";
            menuMoreOptions.Size = new Size(261, 22);
            menuMoreOptions.Text = "More note options";
            // 
            // menuExecuteCode
            // 
            menuExecuteCode.Name = "menuExecuteCode";
            menuExecuteCode.ShortcutKeys = Keys.F5;
            menuExecuteCode.Size = new Size(348, 22);
            menuExecuteCode.Text = "Execute code for selected  notes";
            menuExecuteCode.Click += menu_Click;
            // 
            // menuView
            // 
            menuView.DropDownItems.AddRange(new ToolStripItem[] { menuFoldersExplorer, menuSearchPanel, menuViewS1, menuVerticalPanelForNotes, menuHeaderPanelVisible, menuToolbarVisible, menuMainVisible, menuCompactViewNotesList, menuViewS2, menuListFilterVisible, menuViewS3, menuDarkMode });
            menuView.Name = "menuView";
            menuView.Size = new Size(44, 20);
            menuView.Text = "&View";
            menuView.DropDownOpening += menuView_DropDownOpening;
            // 
            // menuFoldersExplorer
            // 
            menuFoldersExplorer.Checked = true;
            menuFoldersExplorer.CheckState = CheckState.Checked;
            menuFoldersExplorer.Name = "menuFoldersExplorer";
            menuFoldersExplorer.ShortcutKeys = Keys.F11;
            menuFoldersExplorer.Size = new Size(237, 22);
            menuFoldersExplorer.Text = "&Folders explorer";
            menuFoldersExplorer.Click += menu_Click;
            // 
            // menuSearchPanel
            // 
            menuSearchPanel.Name = "menuSearchPanel";
            menuSearchPanel.ShortcutKeys = Keys.Shift | Keys.F11;
            menuSearchPanel.Size = new Size(237, 22);
            menuSearchPanel.Text = "Search panel";
            menuSearchPanel.Click += menu_Click;
            // 
            // menuViewS1
            // 
            menuViewS1.Name = "menuViewS1";
            menuViewS1.Size = new Size(234, 6);
            // 
            // menuVerticalPanelForNotes
            // 
            menuVerticalPanelForNotes.Name = "menuVerticalPanelForNotes";
            menuVerticalPanelForNotes.ShortcutKeys = Keys.Control | Keys.Shift | Keys.F12;
            menuVerticalPanelForNotes.Size = new Size(237, 22);
            menuVerticalPanelForNotes.Text = "Vertical panel for list notes";
            menuVerticalPanelForNotes.Click += menu_Click;
            //
            // menuHeaderPanelVisible
            // 
            menuHeaderPanelVisible.Checked = true;
            menuHeaderPanelVisible.CheckOnClick = true;
            menuHeaderPanelVisible.CheckState = CheckState.Checked;
            menuHeaderPanelVisible.Name = "menuHeaderPanelVisible";
            menuHeaderPanelVisible.ShortcutKeys = Keys.Alt | Keys.F12;
            menuHeaderPanelVisible.Size = new Size(237, 22);
            menuHeaderPanelVisible.Text = "Show header panel";
            menuHeaderPanelVisible.Click += menu_Click;
            // 
            // menuToolbarVisible
            // 
            menuToolbarVisible.Checked = true;
            menuToolbarVisible.CheckState = CheckState.Checked;
            menuToolbarVisible.Name = "menuToolbarVisible";
            menuToolbarVisible.ShortcutKeys = Keys.Control | Keys.F12;
            menuToolbarVisible.Size = new Size(237, 22);
            menuToolbarVisible.Text = "Show toolbar";
            menuToolbarVisible.Click += menu_Click;
            // 
            // menuMainVisible
            // 
            menuMainVisible.Checked = true;
            menuMainVisible.CheckOnClick = true;
            menuMainVisible.CheckState = CheckState.Checked;
            menuMainVisible.Name = "menuMainVisible";
            menuMainVisible.ShortcutKeys = Keys.Shift | Keys.F12;
            menuMainVisible.Size = new Size(237, 22);
            menuMainVisible.Text = "Show main menu";
            menuMainVisible.Click += menu_Click;
            //
            // menuCompactViewNotesList
            //
            menuCompactViewNotesList.Name = "menuCompactViewNotesList";
            menuCompactViewNotesList.ShortcutKeys = Keys.Control | Keys.Alt | Keys.F12;
            menuCompactViewNotesList.Size = new Size(237, 22);
            menuCompactViewNotesList.Text = "Compact view in notes list";
            menuCompactViewNotesList.Click += menu_Click;
            //
            // menuViewS2
            //
            menuViewS2.Name = "menuViewS2";
            menuViewS2.Size = new Size(234, 6);
            //
            // menuListFilterVisible
            //
            menuListFilterVisible.Name = "menuListFilterVisible";
            menuListFilterVisible.ShortcutKeys = Keys.F12;
            menuListFilterVisible.Size = new Size(237, 22);
            menuListFilterVisible.Text = "Show list filter";
            menuListFilterVisible.Click += menu_Click;
            // 
            // menuViewS3
            // 
            menuViewS3.Name = "menuViewS3";
            menuViewS3.Size = new Size(234, 6);
            // 
            // menuDarkMode
            // 
            menuDarkMode.Name = "menuDarkMode";
            menuDarkMode.Size = new Size(237, 22);
            menuDarkMode.Text = "Dark mode";
            menuDarkMode.Click += menu_Click;
            //
            // menuTools
            // 
            menuTools.DropDownItems.AddRange(new ToolStripItem[] { menuKntScriptConsole, menuChat, menuAIAssistant, menuAtlas, menuAppInfoAlarms, menuCOMPortServer, menuKNoteLab, menuToolsS2, menuAIProviders, menuToolsS3, menuUser, menuOptions });
            menuTools.Name = "menuTools";
            menuTools.Size = new Size(46, 20);
            menuTools.Text = "&Tools";
            // 
            // menuKntScriptConsole
            // 
            menuKntScriptConsole.Name = "menuKntScriptConsole";
            menuKntScriptConsole.ShortcutKeys = Keys.F6;
            menuKntScriptConsole.Size = new Size(185, 22);
            menuKntScriptConsole.Text = "Knt&Script console";
            menuKntScriptConsole.Click += menu_Click;
            // 
            // menuChat
            // 
            menuChat.Name = "menuChat";
            menuChat.Size = new Size(185, 22);
            menuChat.Text = "Chat room ...";
            menuChat.Click += menu_Click;
            //
            // menuAIAssistant
            //
            menuAIAssistant.Name = "menuAIAssistant";
            menuAIAssistant.ShortcutKeys = Keys.F7;
            menuAIAssistant.Size = new Size(185, 22);
            menuAIAssistant.Text = "AI Assistant ...";
            menuAIAssistant.Click += menu_Click;
            //
            // menuAtlas
            //
            menuAtlas.Name = "menuAtlas";
            menuAtlas.ShortcutKeys = Keys.F8;
            menuAtlas.Size = new Size(185, 22);
            menuAtlas.Text = "KNote Atlas ...";
            menuAtlas.Click += menu_Click;
            //
            // menuAppInfoAlarms
            //
            menuAppInfoAlarms.Name = "menuAppInfoAlarms";
            menuAppInfoAlarms.Size = new Size(185, 22);
            menuAppInfoAlarms.Text = "Application info alarms ...";
            menuAppInfoAlarms.Click += menu_Click;
            //
            // menuAIProviders
            //
            menuAIProviders.Name = "menuAIProviders";
            menuAIProviders.Size = new Size(185, 22);
            menuAIProviders.Text = "Manage AI providers ...";
            menuAIProviders.Click += menu_Click;
            //
            // menuCOMPortServer
            // 
            menuCOMPortServer.Name = "menuCOMPortServer";
            menuCOMPortServer.Size = new Size(185, 22);
            menuCOMPortServer.Text = "COM port server ...";
            menuCOMPortServer.Click += menu_Click;
            // 
            // menuKNoteLab
            // 
            menuKNoteLab.Name = "menuKNoteLab";
            menuKNoteLab.Size = new Size(185, 22);
            menuKNoteLab.Text = "KNote &lab ...";
            menuKNoteLab.Visible = false;
            menuKNoteLab.Click += menu_Click;
            // 
            // menuToolsS2
            // 
            menuToolsS2.Name = "menuToolsS2";
            menuToolsS2.Size = new Size(182, 6);
            // 
            // menuOptions
            // 
            menuOptions.Name = "menuOptions";
            menuOptions.Size = new Size(185, 22);
            menuOptions.Text = "&Options ...";
            menuOptions.Click += menu_Click;
            // 
            // menuUser
            // 
            menuUser.DropDownItems.AddRange(new ToolStripItem[] { menuUserProfile, menuChangePassword });
            menuUser.Name = "menuUser";
            menuUser.Size = new Size(185, 22);
            menuUser.Text = "&User";
            // 
            // menuUserProfile
            // 
            menuUserProfile.Name = "menuUserProfile";
            menuUserProfile.Size = new Size(185, 22);
            menuUserProfile.Text = "My &profile ...";
            menuUserProfile.Click += menu_Click;
            // 
            // menuChangePassword
            // 
            menuChangePassword.Name = "menuChangePassword";
            menuChangePassword.Size = new Size(185, 22);
            menuChangePassword.Text = "Change pass&word ...";
            menuChangePassword.Click += menu_Click;
            // 
            // menuToolsS3
            // 
            menuToolsS3.Name = "menuToolsS3";
            menuToolsS3.Size = new Size(182, 6);
            // 
            // menuHelp
            // 
            menuHelp.DropDownItems.AddRange(new ToolStripItem[] { menuHelpDoc, menuAbout });
            menuHelp.Name = "menuHelp";
            menuHelp.Size = new Size(24, 20);
            menuHelp.Text = "&?";
            // 
            // menuHelpDoc
            // 
            menuHelpDoc.Name = "menuHelpDoc";
            menuHelpDoc.Size = new Size(119, 22);
            menuHelpDoc.Text = "&Help ...";
            menuHelpDoc.Click += menu_Click;
            // 
            // menuAbout
            // 
            menuAbout.Name = "menuAbout";
            menuAbout.Size = new Size(119, 22);
            menuAbout.Text = "&About ...";
            menuAbout.Click += menu_Click;
            // 
            // statusBarManagement
            // 
            statusBarManagement.Items.AddRange(new ToolStripItem[] { statusLabel2, statusLabelMenuHint, progressBar, statusLabelUser });
            statusBarManagement.Location = new Point(0, 668);
            statusBarManagement.Name = "statusBarManagement";
            statusBarManagement.Padding = new Padding(1, 0, 16, 0);
            statusBarManagement.ShowItemToolTips = true;
            statusBarManagement.Size = new Size(1014, 22);
            statusBarManagement.TabIndex = 3;
            statusBarManagement.Text = "statusStrip1";
            // 
            // statusLabel2
            // 
            statusLabel2.Name = "statusLabel2";
            statusLabel2.Size = new Size(19, 17);
            statusLabel2.Spring = true;
            statusLabel2.Text = "....";
            statusLabel2.TextAlign = ContentAlignment.MiddleLeft;
            //
            // statusLabelMenuHint
            //
            statusLabelMenuHint.BorderStyle = Border3DStyle.RaisedOuter;
            statusLabelMenuHint.Name = "statusLabelMenuHint";
            statusLabelMenuHint.Size = new Size(199, 17);
            statusLabelMenuHint.Text = "Press Shift+F12 to show the menu";
            statusLabelMenuHint.TextAlign = ContentAlignment.MiddleLeft;
            statusLabelMenuHint.Visible = false;
            //
            // progressBar
            // 
            progressBar.Name = "progressBar";
            progressBar.Size = new Size(100, 16);
            progressBar.Visible = false;
            //
            // statusLabelUser
            //
            statusLabelUser.BorderSides = ToolStripStatusLabelBorderSides.Left;
            statusLabelUser.Name = "statusLabelUser";
            statusLabelUser.Size = new Size(16, 17);
            statusLabelUser.TextAlign = ContentAlignment.MiddleRight;
            statusLabelUser.TextImageRelation = TextImageRelation.ImageBeforeText;
            // 
            // toolBarManagement
            // 
            toolBarManagement.Items.AddRange(new ToolStripItem[] { toolNewNote, toolEditNote, toolDeleteNote, toolStripSeparator1, toolPrintNotesList, toolStripSeparator2, toolAIAssistant, toolAtlas, toolStripSeparator3, toolConfiguration });
            toolBarManagement.Location = new Point(0, 24);
            toolBarManagement.Name = "toolBarManagement";
            toolBarManagement.Size = new Size(1014, 25);
            toolBarManagement.TabIndex = 4;
            toolBarManagement.Text = "toolStrip1";
            // 
            // toolNewNote
            // 
            toolNewNote.ImageAlign = ContentAlignment.MiddleLeft;
            toolNewNote.Name = "toolNewNote";
            toolNewNote.Size = new Size(57, 22);
            toolNewNote.Text = "New  ";
            toolNewNote.ToolTipText = "New note";
            toolNewNote.Click += buttonToolBar_Click;
            // 
            // toolEditNote
            // 
            toolEditNote.Name = "toolEditNote";
            toolEditNote.Size = new Size(53, 22);
            toolEditNote.Text = "Edit  ";
            toolEditNote.ToolTipText = "Edit note";
            toolEditNote.Click += buttonToolBar_Click;
            // 
            // toolDeleteNote
            // 
            toolDeleteNote.Name = "toolDeleteNote";
            toolDeleteNote.Size = new Size(66, 22);
            toolDeleteNote.Text = "Delete  ";
            toolDeleteNote.ToolTipText = "Delete note";
            toolDeleteNote.Click += buttonToolBar_Click;
            // 
            // toolStripSeparator1
            // 
            toolStripSeparator1.Name = "toolStripSeparator1";
            toolStripSeparator1.Size = new Size(6, 25);
            // 
            // toolPrintNotesList
            // 
            toolPrintNotesList.Name = "toolPrintNotesList";
            toolPrintNotesList.Size = new Size(58, 22);
            toolPrintNotesList.Text = "Print  ";
            toolPrintNotesList.ToolTipText = "Print notes list";
            toolPrintNotesList.Click += buttonToolBar_Click;
            // 
            // toolStripSeparator2
            // 
            toolStripSeparator2.Name = "toolStripSeparator2";
            toolStripSeparator2.Size = new Size(6, 25);
            // 
            // toolAIAssistant
            // 
            toolAIAssistant.Name = "toolAIAssistant";
            toolAIAssistant.Size = new Size(80, 22);
            toolAIAssistant.Text = "AI Assistant  ";
            toolAIAssistant.ToolTipText = "AI Assistant (F7)";
            toolAIAssistant.Click += buttonToolBar_Click;
            // 
            // toolAtlas
            // 
            toolAtlas.Name = "toolAtlas";
            toolAtlas.Size = new Size(80, 22);
            toolAtlas.Text = "KNote Atlas  ";
            toolAtlas.ToolTipText = "KNote Atlas (F8)";
            toolAtlas.Click += buttonToolBar_Click;
            // 
            // toolStripSeparator3
            // 
            toolStripSeparator3.Name = "toolStripSeparator3";
            toolStripSeparator3.Size = new Size(6, 25);
            // 
            // toolConfiguration
            // 
            toolConfiguration.Name = "toolConfiguration";
            toolConfiguration.Size = new Size(107, 22);
            toolConfiguration.Text = "Configuration  ";
            toolConfiguration.ToolTipText = "Repository configuration";
            toolConfiguration.Click += buttonToolBar_Click;
            // 
            // panelSupManagement
            // 
            panelSupManagement.BackColor = SystemColors.ControlDarkDark;
            panelSupManagement.Controls.Add(labelReResources);
            panelSupManagement.Controls.Add(labelRepAliasCon);
            panelSupManagement.Controls.Add(labelFolderDetail);
            panelSupManagement.Controls.Add(labelFolder);
            panelSupManagement.Controls.Add(pictureBoxFolder);
            panelSupManagement.Dock = DockStyle.Top;
            panelSupManagement.Location = new Point(0, 49);
            panelSupManagement.Margin = new Padding(4, 3, 4, 3);
            panelSupManagement.Name = "panelSupManagement";
            panelSupManagement.Size = new Size(1014, 50);
            panelSupManagement.TabIndex = 5;
            // 
            // labelReResources
            // 
            labelReResources.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            labelReResources.BackColor = SystemColors.ControlDarkDark;
            labelReResources.ForeColor = Color.White;
            labelReResources.Location = new Point(623, 28);
            labelReResources.Margin = new Padding(0, 4, 0, 4);
            labelReResources.Name = "labelReResources";
            labelReResources.Size = new Size(382, 18);
            labelReResources.TabIndex = 4;
            labelReResources.Text = "-";
            labelReResources.TextAlign = ContentAlignment.MiddleRight;
            // 
            // labelRepAliasCon
            // 
            labelRepAliasCon.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            labelRepAliasCon.BackColor = SystemColors.ControlDarkDark;
            labelRepAliasCon.ForeColor = Color.White;
            labelRepAliasCon.Location = new Point(623, 5);
            labelRepAliasCon.Margin = new Padding(0, 4, 0, 4);
            labelRepAliasCon.Name = "labelRepAliasCon";
            labelRepAliasCon.Size = new Size(382, 18);
            labelRepAliasCon.TabIndex = 3;
            labelRepAliasCon.Text = "-";
            labelRepAliasCon.TextAlign = ContentAlignment.MiddleRight;
            // 
            // labelFolderDetail
            // 
            labelFolderDetail.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            labelFolderDetail.BackColor = SystemColors.ControlDarkDark;
            labelFolderDetail.ForeColor = Color.White;
            labelFolderDetail.Location = new Point(55, 26);
            labelFolderDetail.Margin = new Padding(0);
            labelFolderDetail.Name = "labelFolderDetail";
            labelFolderDetail.Size = new Size(560, 20);
            labelFolderDetail.TabIndex = 2;
            labelFolderDetail.Text = "Uncatalog notes folder";
            labelFolderDetail.TextAlign = ContentAlignment.MiddleLeft;
            labelFolderDetail.Click += labelFolderDetail_Click;
            // 
            // labelFolder
            // 
            labelFolder.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            labelFolder.BackColor = SystemColors.ControlDarkDark;
            labelFolder.Font = new Font("Microsoft Sans Serif", 9.75F, FontStyle.Bold);
            labelFolder.ForeColor = Color.White;
            labelFolder.Location = new Point(55, 0);
            labelFolder.Margin = new Padding(4, 0, 4, 0);
            labelFolder.Name = "labelFolder";
            labelFolder.Size = new Size(560, 33);
            labelFolder.TabIndex = 1;
            labelFolder.Text = "[ - Not Catalogued ]";
            labelFolder.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pictureBoxFolder
            // 
            pictureBoxFolder.Location = new Point(8, 5);
            pictureBoxFolder.Margin = new Padding(4, 3, 4, 3);
            pictureBoxFolder.Name = "pictureBoxFolder";
            pictureBoxFolder.Size = new Size(42, 39);
            pictureBoxFolder.TabIndex = 0;
            pictureBoxFolder.TabStop = false;
            // 
            // splitContainer1
            // 
            splitContainer1.BorderStyle = BorderStyle.FixedSingle;
            splitContainer1.Dock = DockStyle.Fill;
            splitContainer1.Location = new Point(0, 99);
            splitContainer1.Margin = new Padding(4, 3, 4, 3);
            splitContainer1.Name = "splitContainer1";
            // 
            // splitContainer1.Panel1
            // 
            splitContainer1.Panel1.BackColor = SystemColors.Control;
            splitContainer1.Panel1.Controls.Add(tabExplorers);
            splitContainer1.Panel1.Padding = new Padding(3);
            splitContainer1.Panel1MinSize = 20;
            // 
            // splitContainer1.Panel2
            // 
            splitContainer1.Panel2.Controls.Add(splitContainer2);
            splitContainer1.Size = new Size(1014, 569);
            splitContainer1.SplitterDistance = 294;
            splitContainer1.SplitterWidth = 6;
            splitContainer1.TabIndex = 6;
            // 
            // tabExplorers
            //
            tabExplorers.Controls.Add(tabTreeFolders);
            tabExplorers.Controls.Add(tabSearch);
            tabExplorers.Dock = DockStyle.Fill;
            tabExplorers.ImageList = imageTabExplorer;
            tabExplorers.Location = new Point(0, 0);
            tabExplorers.Margin = new Padding(4, 3, 4, 3);
            tabExplorers.Name = "tabExplorers";
            tabExplorers.Padding = new Point(6, 6);
            tabExplorers.SelectedIndex = 0;
            tabExplorers.Size = new Size(294, 569);
            tabExplorers.TabIndex = 0;
            tabExplorers.SelectedIndexChanged += tabExplorers_SelectedIndexChanged;
            // 
            // tabTreeFolders
            // 
            tabTreeFolders.ImageIndex = 0;
            tabTreeFolders.Location = new Point(4, 30);
            tabTreeFolders.Margin = new Padding(4, 3, 4, 3);
            tabTreeFolders.Name = "tabTreeFolders";
            tabTreeFolders.Padding = new Padding(0);
            tabTreeFolders.Size = new Size(278, 526);
            tabTreeFolders.TabIndex = 0;
            tabTreeFolders.Text = "Tree folders  ";
            tabTreeFolders.ToolTipText = "Tree folders view";
            tabTreeFolders.UseVisualStyleBackColor = true;
            // 
            // tabSearch
            //
            tabSearch.Controls.Add(panelSearchContent);
            tabSearch.Controls.Add(panelSearchToggle);
            tabSearch.ImageIndex = 1;
            tabSearch.Location = new Point(4, 30);
            tabSearch.Margin = new Padding(4, 3, 4, 3);
            tabSearch.Name = "tabSearch";
            tabSearch.Padding = new Padding(4, 3, 4, 3);
            tabSearch.Size = new Size(278, 526);
            tabSearch.TabIndex = 1;
            tabSearch.Text = "Search  ";
            tabSearch.ToolTipText = "Search panel";
            tabSearch.UseVisualStyleBackColor = true;
            //
            // panelSearchToggle
            //
            panelSearchToggle.Controls.Add(buttonQuickSearchMode);
            panelSearchToggle.Controls.Add(buttonFilterMode);
            panelSearchToggle.Dock = DockStyle.Top;
            panelSearchToggle.Location = new Point(4, 4);
            panelSearchToggle.Name = "panelSearchToggle";
            panelSearchToggle.Size = new Size(270, 35);
            panelSearchToggle.TabIndex = 0;
            //
            // buttonQuickSearchMode
            //
            buttonQuickSearchMode.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            buttonQuickSearchMode.FlatStyle = FlatStyle.Flat;
            buttonQuickSearchMode.Location = new Point(3, 3);
            buttonQuickSearchMode.Name = "buttonQuickSearchMode";
            buttonQuickSearchMode.Size = new Size(130, 28);
            buttonQuickSearchMode.TabIndex = 0;
            buttonQuickSearchMode.Text = "Quick search";
            buttonQuickSearchMode.UseVisualStyleBackColor = true;
            buttonQuickSearchMode.Click += buttonQuickSearchMode_Click;
            //
            // buttonFilterMode
            //
            buttonFilterMode.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            buttonFilterMode.FlatStyle = FlatStyle.Flat;
            buttonFilterMode.Location = new Point(137, 3);
            buttonFilterMode.Name = "buttonFilterMode";
            buttonFilterMode.Size = new Size(130, 28);
            buttonFilterMode.TabIndex = 1;
            buttonFilterMode.Text = "Filter";
            buttonFilterMode.UseVisualStyleBackColor = true;
            buttonFilterMode.Click += buttonFilterMode_Click;
            //
            // panelSearchContent
            //
            panelSearchContent.Dock = DockStyle.Fill;
            panelSearchContent.Location = new Point(4, 39);
            panelSearchContent.Name = "panelSearchContent";
            panelSearchContent.Size = new Size(270, 483);
            panelSearchContent.TabIndex = 1;
            //
            // imageTabExplorer
            // 
            // 
            // splitContainer2
            // 
            splitContainer2.BorderStyle = BorderStyle.FixedSingle;
            splitContainer2.Dock = DockStyle.Fill;
            splitContainer2.Location = new Point(0, 0);
            splitContainer2.Margin = new Padding(4, 3, 4, 3);
            splitContainer2.Name = "splitContainer2";
            splitContainer2.Orientation = Orientation.Horizontal;
            // 
            // splitContainer2.Panel1
            // 
            splitContainer2.Panel1.BackColor = SystemColors.Control;
            // 
            // splitContainer2.Panel2
            // 
            splitContainer2.Panel2.BackColor = SystemColors.Control;
            splitContainer2.Size = new Size(714, 569);
            splitContainer2.SplitterDistance = 192;
            splitContainer2.SplitterWidth = 7;
            splitContainer2.TabIndex = 0;
            // 
            // menuExecuteCodeInNewTask
            // 
            menuExecuteCodeInNewTask.Name = "menuExecuteCodeInNewTask";
            menuExecuteCodeInNewTask.ShortcutKeys = Keys.Control | Keys.F5;
            menuExecuteCodeInNewTask.Size = new Size(348, 22);
            menuExecuteCodeInNewTask.Text = "Execute code for selected notes in new task";
            menuExecuteCodeInNewTask.Click += menu_Click;
            //
            // menuExecuteCodeStdOutConsole
            //
            menuExecuteCodeStdOutConsole.Name = "menuExecuteCodeStdOutConsole";
            menuExecuteCodeStdOutConsole.ShortcutKeys = Keys.Shift | Keys.F5;
            menuExecuteCodeStdOutConsole.Size = new Size(348, 22);
            menuExecuteCodeStdOutConsole.Text = "Execute code for selected notes in stdout console";
            menuExecuteCodeStdOutConsole.Click += menu_Click;
            //
            // KNoteManagementForm
            //
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1014, 690);
            Controls.Add(splitContainer1);
            Controls.Add(panelSupManagement);
            Controls.Add(toolBarManagement);
            Controls.Add(statusBarManagement);
            Controls.Add(menuManagement);
            KeyPreview = true;
            Margin = new Padding(4, 3, 4, 3);
            Name = "KNoteManagementForm";
            Text = "KNote Management";
            FormClosing += KNoteManagementForm_FormClosing;
            Load += KNoteManagementForm_Load;
            menuManagement.ResumeLayout(false);
            menuManagement.PerformLayout();
            statusBarManagement.ResumeLayout(false);
            statusBarManagement.PerformLayout();
            toolBarManagement.ResumeLayout(false);
            toolBarManagement.PerformLayout();
            panelSupManagement.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)pictureBoxFolder).EndInit();
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            tabExplorers.ResumeLayout(false);
            tabSearch.ResumeLayout(false);
            panelSearchToggle.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer2).EndInit();
            splitContainer2.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        private MenuStrip menuManagement;
        private ToolStripMenuItem menuFile;
        private ToolStripMenuItem menuRepositories;
        private ToolStripMenuItem menuCreateRepository;
        private ToolStripMenuItem menuAddRepositoryLink;
        private ToolStripMenuItem menuManagementRepository;
        private ToolStripMenuItem menuRemoveRepositoryLink;
        private ToolStripSeparator toolMenuIRepositoryS1;
        private ToolStripMenuItem menuRefreshTreeFolders;
        private ToolStripSeparator toolMenuIRepositoryS2;
        private ToolStripMenuItem menuImportData;
        private ToolStripMenuItem menuFolders;
        private ToolStripMenuItem menuNewFolder;
        private ToolStripMenuItem menuEditFolder;
        private ToolStripMenuItem menuDeleteFolder;
        private ToolStripSeparator menuFileS1;
        private ToolStripMenuItem menuPrint;
        private ToolStripMenuItem menuPrintNotesList;
        private ToolStripMenuItem menuPrintNotesBook;
        private ToolStripMenuItem menuExportNotesListCsv;
        private ToolStripMenuItem menuPrintSelectedNote;
        private ToolStripSeparator menuFileS3;
        private ToolStripMenuItem menuHide;
        private ToolStripSeparator menuFilesS2;
        private ToolStripMenuItem menuExit;
        private ToolStripMenuItem menuEdit;
        private ToolStripMenuItem menuNewNote;
        private ToolStripMenuItem menuEditNote;
        private ToolStripMenuItem menuDeleteNote;
        private ToolStripSeparator menuEditS1;
        private ToolStripMenuItem menuMoveSelectedNotes;
        private ToolStripMenuItem menuRefreshNotesList;
        private ToolStripSeparator menuEditS2;
        private ToolStripMenuItem menuAddTags;
        private ToolStripMenuItem menuRemoveTags;
        private ToolStripMenuItem menuTraceSelectedNotesTo;
        private ToolStripMenuItem menuTraceSelectedNotesFrom;
        private ToolStripSeparator menuEditS3;
        private ToolStripMenuItem menuMoreOptions;
        private ToolStripMenuItem menuExecuteCode;
        private ToolStripMenuItem menuView;
        private ToolStripMenuItem menuFoldersExplorer;
        private ToolStripMenuItem menuSearchPanel;
        private ToolStripMenuItem menuTools;
        private ToolStripSeparator menuToolsS2;
        private ToolStripMenuItem menuKntScriptConsole;
        private ToolStripMenuItem menuKNoteLab;
        private ToolStripMenuItem menuOptions;
        private ToolStripSeparator menuToolsS3;
        private ToolStripMenuItem menuUser;
        private ToolStripMenuItem menuUserProfile;
        private ToolStripMenuItem menuChangePassword;
        private ToolStripMenuItem menuHelp;
        private ToolStripMenuItem menuHelpDoc;
        private ToolStripMenuItem menuAbout;
        private StatusStrip statusBarManagement;
        private ToolStripStatusLabel statusLabel2;
        private ToolStripStatusLabel statusLabelMenuHint;
        private ToolStrip toolBarManagement;
        private ToolStripButton toolNewNote;
        private ToolStripButton toolEditNote;
        private ToolStripButton toolDeleteNote;
        private ToolStripSeparator toolStripSeparator1;
        private ToolStripSeparator toolStripSeparator2;
        private ToolStripButton toolPrintNotesList;
        private ToolStripButton toolAIAssistant;
        private ToolStripButton toolAtlas;
        private ToolStripSeparator toolStripSeparator3;
        private ToolStripButton toolConfiguration;
        private Panel panelSupManagement;
        private Label labelFolderDetail;
        private Label labelFolder;
        private PictureBox pictureBoxFolder;
        private SplitContainer splitContainer1;
        private SplitContainer splitContainer2;
        private KNote.ClientWin.Utils.FlushTabControl tabExplorers;
        private TabPage tabTreeFolders;
        private TabPage tabSearch;
        private Panel panelSearchToggle;
        private Button buttonQuickSearchMode;
        private Button buttonFilterMode;
        private Panel panelSearchContent;
        private ImageList imageTabExplorer;
        #endregion

        private ToolStripMenuItem menuNewNoteAsPostIt;
        private ToolStripMenuItem menuEditNoteAsPostIt;
        private ToolStripMenuItem menuHeaderPanelVisible;
        private ToolStripMenuItem menuMainVisible;
        private ToolStripMenuItem menuCompactViewNotesList;
        private ToolStripMenuItem menuVerticalPanelForNotes;
        private ToolStripMenuItem menuListFilterVisible;
        private ToolStripSeparator menuViewS1;
        private ToolStripSeparator menuViewS2;
        private ToolStripSeparator menuViewS3;
        private ToolStripMenuItem menuDarkMode;
        private ToolStripMenuItem menuToolbarVisible;
        private ToolStripMenuItem menuChat;
        private ToolStripMenuItem menuAIAssistant;
        private ToolStripMenuItem menuAtlas;
        private ToolStripMenuItem menuAppInfoAlarms;
        private ToolStripMenuItem menuAIProviders;
        private ToolStripProgressBar progressBar;
        private ToolStripStatusLabel statusLabelUser;
        private ToolStripMenuItem menuCOMPortServer;
        private Label labelReResources;
        private Label labelRepAliasCon;
        private ToolStripMenuItem menuExecuteCodeInNewTask;
        private ToolStripMenuItem menuExecuteCodeStdOutConsole;
    }
}