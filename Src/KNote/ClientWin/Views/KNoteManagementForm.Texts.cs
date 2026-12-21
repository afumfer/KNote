using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Views;

// The texts of the designer in the language of the interface (Docs/Dev/Localizacion.md): the designer keeps the English ones,
// and a test checks that both are the same. Called after InitializeComponent.
partial class KNoteManagementForm
{
    private void ApplyTexts()
    {
        menuCOMPortServer.Text = WinTexts.KNoteManagementForm_MenuCOMPortServer;
        menuManagement.Text = WinTexts.KNoteManagementForm_MenuManagement;
        menuFile.Text = WinTexts.KNoteManagementForm_MenuFile;
        menuRepositories.Text = WinTexts.KNoteManagementForm_MenuRepositories;
        menuCreateRepository.Text = WinTexts.KNoteManagementForm_MenuCreateRepository;
        menuManagementRepository.Text = WinTexts.KNoteManagementForm_MenuManagementRepository;
        menuAddRepositoryLink.Text = WinTexts.KNoteManagementForm_MenuAddRepositoryLink;
        menuRemoveRepositoryLink.Text = WinTexts.KNoteManagementForm_MenuRemoveRepositoryLink;
        menuRefreshTreeFolders.Text = WinTexts.KNoteManagementForm_MenuRefreshTreeFolders;
        menuImportData.Text = WinTexts.KNoteManagementForm_MenuImportData;
        menuFolders.Text = WinTexts.KNoteManagementForm_MenuFolders;
        menuNewFolder.Text = WinTexts.KNoteManagementForm_MenuNewFolder;
        menuEditFolder.Text = WinTexts.KNoteManagementForm_MenuEditFolder;
        menuDeleteFolder.Text = WinTexts.KNoteManagementForm_MenuDeleteFolder;
        menuPrint.Text = WinTexts.KNoteManagementForm_MenuPrint;
        menuPrintNotesList.Text = WinTexts.KNoteManagementForm_MenuPrintNotesList;
        menuPrintNotesBook.Text = WinTexts.KNoteManagementForm_MenuPrintNotesBook;
        menuExportNotesListCsv.Text = WinTexts.KNoteManagementForm_MenuExportNotesListCsv;
        menuPrintSelectedNote.Text = WinTexts.KNoteManagementForm_MenuPrintSelectedNote;
        menuHide.Text = WinTexts.KNoteManagementForm_MenuHide;
        menuExit.Text = WinTexts.KNoteManagementForm_MenuExit;
        menuEdit.Text = WinTexts.KNoteManagementForm_MenuEdit;
        menuNewNote.Text = WinTexts.KNoteManagementForm_MenuNewNote;
        menuNewNoteAsPostIt.Text = WinTexts.KNoteManagementForm_MenuNewNoteAsPostIt;
        menuEditNote.Text = WinTexts.KNoteManagementForm_MenuEditNote;
        menuEditNoteAsPostIt.Text = WinTexts.KNoteManagementForm_MenuEditNoteAsPostIt;
        menuDeleteNote.Text = WinTexts.KNoteManagementForm_MenuDeleteNote;
        menuMoveSelectedNotes.Text = WinTexts.KNoteManagementForm_MenuMoveSelectedNotes;
        menuRefreshNotesList.Text = WinTexts.KNoteManagementForm_MenuRefreshNotesList;
        menuAddTags.Text = WinTexts.KNoteManagementForm_MenuAddTags;
        menuRemoveTags.Text = WinTexts.KNoteManagementForm_MenuRemoveTags;
        menuTraceSelectedNotesTo.Text = WinTexts.KNoteManagementForm_MenuTraceSelectedNotesTo;
        menuTraceSelectedNotesFrom.Text = WinTexts.KNoteManagementForm_MenuTraceSelectedNotesFrom;
        menuMoreOptions.Text = WinTexts.KNoteManagementForm_MenuMoreOptions;
        menuExecuteCode.Text = WinTexts.KNoteManagementForm_MenuExecuteCode;
        menuView.Text = WinTexts.KNoteManagementForm_MenuView;
        menuFoldersExplorer.Text = WinTexts.KNoteManagementForm_MenuFoldersExplorer;
        menuSearchPanel.Text = WinTexts.KNoteManagementForm_MenuSearchPanel;
        menuVerticalPanelForNotes.Text = WinTexts.KNoteManagementForm_MenuVerticalPanelForNotes;
        menuHeaderPanelVisible.Text = WinTexts.KNoteManagementForm_MenuHeaderPanelVisible;
        menuToolbarVisible.Text = WinTexts.KNoteManagementForm_MenuToolbarVisible;
        menuMainVisible.Text = WinTexts.KNoteManagementForm_MenuMainVisible;
        menuCompactViewNotesList.Text = WinTexts.KNoteManagementForm_MenuCompactViewNotesList;
        menuListFilterVisible.Text = WinTexts.KNoteManagementForm_MenuListFilterVisible;
        menuDarkMode.Text = WinTexts.KNoteManagementForm_MenuDarkMode;
        menuTools.Text = WinTexts.KNoteManagementForm_MenuTools;
        menuKntScriptConsole.Text = WinTexts.KNoteManagementForm_MenuKntScriptConsole;
        menuChat.Text = WinTexts.KNoteManagementForm_MenuChat;
        menuAIAssistant.Text = WinTexts.KNoteManagementForm_MenuAIAssistant;
        menuAtlas.Text = WinTexts.KNoteManagementForm_MenuAtlas;
        menuAppInfoAlarms.Text = WinTexts.KNoteManagementForm_MenuAppInfoAlarms;
        menuAIProviders.Text = WinTexts.KNoteManagementForm_MenuAIProviders;
        menuKNoteLab.Text = WinTexts.KNoteManagementForm_MenuKNoteLab;
        menuOptions.Text = WinTexts.KNoteManagementForm_MenuOptions;
        menuUser.Text = WinTexts.KNoteManagementForm_MenuUser;
        menuUserProfile.Text = WinTexts.KNoteManagementForm_MenuUserProfile;
        menuChangePassword.Text = WinTexts.KNoteManagementForm_MenuChangePassword;
        menuHelpDoc.Text = WinTexts.KNoteManagementForm_MenuHelpDoc;
        menuAbout.Text = WinTexts.KNoteManagementForm_MenuAbout;
        statusLabelMenuHint.Text = WinTexts.KNoteManagementForm_StatusLabelMenuHint;
        toolNewNote.Text = WinTexts.KNoteManagementForm_ToolNewNote;
        toolNewNote.ToolTipText = WinTexts.KNoteManagementForm_ToolNewNote_ToolTipText;
        toolEditNote.Text = WinTexts.KNoteManagementForm_ToolEditNote;
        toolEditNote.ToolTipText = WinTexts.KNoteManagementForm_ToolEditNote_ToolTipText;
        toolDeleteNote.Text = WinTexts.KNoteManagementForm_ToolDeleteNote;
        toolDeleteNote.ToolTipText = WinTexts.KNoteManagementForm_ToolDeleteNote_ToolTipText;
        toolPrintNotesList.Text = WinTexts.KNoteManagementForm_ToolPrintNotesList;
        toolPrintNotesList.ToolTipText = WinTexts.KNoteManagementForm_ToolPrintNotesList_ToolTipText;
        toolAIAssistant.Text = WinTexts.KNoteManagementForm_ToolAIAssistant;
        toolAIAssistant.ToolTipText = WinTexts.KNoteManagementForm_ToolAIAssistant_ToolTipText;
        toolAtlas.ToolTipText = WinTexts.KNoteManagementForm_ToolAtlas_ToolTipText;
        toolConfiguration.Text = WinTexts.KNoteManagementForm_ToolConfiguration;
        toolConfiguration.ToolTipText = WinTexts.KNoteManagementForm_ToolConfiguration_ToolTipText;
        labelFolderDetail.Text = WinTexts.KNoteManagementForm_LabelFolderDetail;
        labelFolder.Text = WinTexts.KNoteManagementForm_LabelFolder;
        tabTreeFolders.Text = WinTexts.KNoteManagementForm_TabTreeFolders;
        tabTreeFolders.ToolTipText = WinTexts.KNoteManagementForm_TabTreeFolders_ToolTipText;
        tabSearch.Text = WinTexts.KNoteManagementForm_TabSearch;
        tabSearch.ToolTipText = WinTexts.KNoteManagementForm_TabSearch_ToolTipText;
        buttonQuickSearchMode.Text = WinTexts.KNoteManagementForm_ButtonQuickSearchMode;
        buttonFilterMode.Text = WinTexts.KNoteManagementForm_ButtonFilterMode;
        menuExecuteCodeInNewTask.Text = WinTexts.KNoteManagementForm_MenuExecuteCodeInNewTask;
        menuExecuteCodeStdOutConsole.Text = WinTexts.KNoteManagementForm_MenuExecuteCodeStdOutConsole;
        Text = WinTexts.KNoteManagementForm_Text;
    }
}
