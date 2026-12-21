
namespace KNote.ClientWin.Views
{
    partial class OptionsEditorForm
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
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(OptionsEditorForm));
            this.buttonCancel = new System.Windows.Forms.Button();
            this.buttonAccept = new System.Windows.Forms.Button();
            this.panelForm = new System.Windows.Forms.Panel();
            this.tabOptions = new System.Windows.Forms.TabControl();
            this.tabGlobalOptions = new System.Windows.Forms.TabPage();
            this.tabEmailOptions = new System.Windows.Forms.TabPage();
            this.labelSmtpHost = new System.Windows.Forms.Label();
            this.textSmtpHost = new System.Windows.Forms.TextBox();
            this.labelSmtpPort = new System.Windows.Forms.Label();
            this.textSmtpPort = new System.Windows.Forms.TextBox();
            this.checkSmtpEnableSsl = new System.Windows.Forms.CheckBox();
            this.checkProcessEmailAlarms = new System.Windows.Forms.CheckBox();
            this.labelSmtpFromAddress = new System.Windows.Forms.Label();
            this.textSmtpFromAddress = new System.Windows.Forms.TextBox();
            this.labelSmtpFromDisplayName = new System.Windows.Forms.Label();
            this.textSmtpFromDisplayName = new System.Windows.Forms.TextBox();
            this.labelSmtpUsername = new System.Windows.Forms.Label();
            this.textSmtpUsername = new System.Windows.Forms.TextBox();
            this.labelSmtpPassword = new System.Windows.Forms.Label();
            this.textSmtpPassword = new System.Windows.Forms.TextBox();
            this.labelTestEmailTo = new System.Windows.Forms.Label();
            this.textTestEmailTo = new System.Windows.Forms.TextBox();
            this.buttonTestSmtp = new System.Windows.Forms.Button();
            this.textAutosaveSeconds = new System.Windows.Forms.TextBox();
            this.textAlarmSeconds = new System.Windows.Forms.TextBox();
            this.label2 = new System.Windows.Forms.Label();
            this.labelAlarmSeconds = new System.Windows.Forms.Label();
            this.checkAutoSaveActivated = new System.Windows.Forms.CheckBox();
            this.checkBackgroundWork = new System.Windows.Forms.CheckBox();
            this.checkAlarmActivated = new System.Windows.Forms.CheckBox();
            this.openFileDialog = new System.Windows.Forms.OpenFileDialog();
            this.tabChatRoomOptions = new System.Windows.Forms.TabPage();
            this.labelChatHubUrl = new System.Windows.Forms.Label();
            this.textChatHubUrl = new System.Windows.Forms.TextBox();
            this.labelChatHubUrlHelp = new System.Windows.Forms.Label();
            this.labelChatUserName = new System.Windows.Forms.Label();
            this.textChatUserName = new System.Windows.Forms.TextBox();
            this.labelChatPassword = new System.Windows.Forms.Label();
            this.textChatPassword = new System.Windows.Forms.TextBox();
            this.buttonChatSignIn = new System.Windows.Forms.Button();
            this.buttonChatSignOut = new System.Windows.Forms.Button();
            this.labelChatStatus = new System.Windows.Forms.Label();
            this.labelColorMode = new System.Windows.Forms.Label();
            this.comboColorMode = new System.Windows.Forms.ComboBox();
            this.labelAuthenticationMode = new System.Windows.Forms.Label();
            this.comboAuthenticationMode = new System.Windows.Forms.ComboBox();
            this.labelUiLanguage = new System.Windows.Forms.Label();
            this.comboUiLanguage = new System.Windows.Forms.ComboBox();
            this.panelForm.SuspendLayout();
            this.tabOptions.SuspendLayout();
            this.tabGlobalOptions.SuspendLayout();
            this.tabEmailOptions.SuspendLayout();
            this.tabChatRoomOptions.SuspendLayout();
            this.SuspendLayout();
            // 
            // buttonCancel
            // 
            this.buttonCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonCancel.Location = new System.Drawing.Point(407, 287);
            this.buttonCancel.Name = "buttonCancel";
            this.buttonCancel.Size = new System.Drawing.Size(78, 29);
            this.buttonCancel.TabIndex = 12;
            this.buttonCancel.Text = "&Cancel";
            this.buttonCancel.UseVisualStyleBackColor = true;
            this.buttonCancel.Click += new System.EventHandler(this.buttonCancel_Click);
            // 
            // buttonAccept
            // 
            this.buttonAccept.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonAccept.Location = new System.Drawing.Point(325, 287);
            this.buttonAccept.Name = "buttonAccept";
            this.buttonAccept.Size = new System.Drawing.Size(76, 29);
            this.buttonAccept.TabIndex = 11;
            this.buttonAccept.Text = "&Accept";
            this.buttonAccept.UseVisualStyleBackColor = true;
            this.buttonAccept.Click += new System.EventHandler(this.buttonAccept_Click);
            // 
            // panelForm
            // 
            this.panelForm.Controls.Add(this.tabOptions);
            this.panelForm.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelForm.Location = new System.Drawing.Point(0, 0);
            this.panelForm.Name = "panelForm";
            this.panelForm.Size = new System.Drawing.Size(497, 276);
            this.panelForm.TabIndex = 10;
            // 
            // tabOptions
            // 
            this.tabOptions.Controls.Add(this.tabGlobalOptions);
            this.tabOptions.Controls.Add(this.tabEmailOptions);
            this.tabOptions.Controls.Add(this.tabChatRoomOptions);
            this.tabOptions.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.tabOptions.Location = new System.Drawing.Point(6, 6);
            this.tabOptions.Name = "tabOptions";
            this.tabOptions.SelectedIndex = 0;
            this.tabOptions.Size = new System.Drawing.Size(485, 268);
            this.tabOptions.TabIndex = 18;
            // 
            // tabGlobalOptions
            // 
            this.tabGlobalOptions.Controls.Add(this.comboUiLanguage);
            this.tabGlobalOptions.Controls.Add(this.labelUiLanguage);
            this.tabGlobalOptions.Controls.Add(this.checkBackgroundWork);
            this.tabGlobalOptions.Controls.Add(this.comboAuthenticationMode);
            this.tabGlobalOptions.Controls.Add(this.labelAuthenticationMode);
            this.tabGlobalOptions.Controls.Add(this.comboColorMode);
            this.tabGlobalOptions.Controls.Add(this.labelColorMode);
            this.tabGlobalOptions.Controls.Add(this.textAutosaveSeconds);
            this.tabGlobalOptions.Controls.Add(this.textAlarmSeconds);
            this.tabGlobalOptions.Controls.Add(this.label2);
            this.tabGlobalOptions.Controls.Add(this.labelAlarmSeconds);
            this.tabGlobalOptions.Controls.Add(this.checkAutoSaveActivated);
            this.tabGlobalOptions.Controls.Add(this.checkAlarmActivated);
            this.tabGlobalOptions.Location = new System.Drawing.Point(4, 24);
            this.tabGlobalOptions.Name = "tabGlobalOptions";
            this.tabGlobalOptions.Padding = new System.Windows.Forms.Padding(3);
            this.tabGlobalOptions.Size = new System.Drawing.Size(477, 240);
            this.tabGlobalOptions.TabIndex = 0;
            this.tabGlobalOptions.Text = "Global options";
            this.tabGlobalOptions.UseVisualStyleBackColor = true;
            //
            // tabEmailOptions
            //
            this.tabEmailOptions.Controls.Add(this.labelSmtpHost);
            this.tabEmailOptions.Controls.Add(this.textSmtpHost);
            this.tabEmailOptions.Controls.Add(this.labelSmtpPort);
            this.tabEmailOptions.Controls.Add(this.textSmtpPort);
            this.tabEmailOptions.Controls.Add(this.checkSmtpEnableSsl);
            this.tabEmailOptions.Controls.Add(this.checkProcessEmailAlarms);
            this.tabEmailOptions.Controls.Add(this.labelSmtpFromAddress);
            this.tabEmailOptions.Controls.Add(this.textSmtpFromAddress);
            this.tabEmailOptions.Controls.Add(this.labelSmtpFromDisplayName);
            this.tabEmailOptions.Controls.Add(this.textSmtpFromDisplayName);
            this.tabEmailOptions.Controls.Add(this.labelSmtpUsername);
            this.tabEmailOptions.Controls.Add(this.textSmtpUsername);
            this.tabEmailOptions.Controls.Add(this.labelSmtpPassword);
            this.tabEmailOptions.Controls.Add(this.textSmtpPassword);
            this.tabEmailOptions.Controls.Add(this.labelTestEmailTo);
            this.tabEmailOptions.Controls.Add(this.textTestEmailTo);
            this.tabEmailOptions.Controls.Add(this.buttonTestSmtp);
            this.tabEmailOptions.Location = new System.Drawing.Point(4, 24);
            this.tabEmailOptions.Name = "tabEmailOptions";
            this.tabEmailOptions.Padding = new System.Windows.Forms.Padding(3);
            this.tabEmailOptions.Size = new System.Drawing.Size(477, 240);
            this.tabEmailOptions.TabIndex = 1;
            this.tabEmailOptions.Text = "Email (SMTP)";
            this.tabEmailOptions.UseVisualStyleBackColor = true;
            //
            // labelSmtpHost
            //
            this.labelSmtpHost.AutoSize = true;
            this.labelSmtpHost.Location = new System.Drawing.Point(9, 16);
            this.labelSmtpHost.Name = "labelSmtpHost";
            this.labelSmtpHost.Size = new System.Drawing.Size(68, 15);
            this.labelSmtpHost.TabIndex = 0;
            this.labelSmtpHost.Text = "SMTP host:";
            //
            // textSmtpHost
            //
            this.textSmtpHost.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textSmtpHost.Location = new System.Drawing.Point(127, 12);
            this.textSmtpHost.Name = "textSmtpHost";
            this.textSmtpHost.Size = new System.Drawing.Size(244, 23);
            this.textSmtpHost.TabIndex = 1;
            //
            // labelSmtpPort
            //
            this.labelSmtpPort.AutoSize = true;
            this.labelSmtpPort.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.labelSmtpPort.Location = new System.Drawing.Point(379, 16);
            this.labelSmtpPort.Name = "labelSmtpPort";
            this.labelSmtpPort.Size = new System.Drawing.Size(32, 15);
            this.labelSmtpPort.TabIndex = 2;
            this.labelSmtpPort.Text = "Port:";
            //
            // textSmtpPort
            //
            this.textSmtpPort.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.textSmtpPort.Location = new System.Drawing.Point(414, 12);
            this.textSmtpPort.Name = "textSmtpPort";
            this.textSmtpPort.Size = new System.Drawing.Size(50, 23);
            this.textSmtpPort.TabIndex = 3;
            //
            // checkSmtpEnableSsl
            //
            this.checkSmtpEnableSsl.AutoSize = true;
            this.checkSmtpEnableSsl.Location = new System.Drawing.Point(127, 47);
            this.checkSmtpEnableSsl.Name = "checkSmtpEnableSsl";
            this.checkSmtpEnableSsl.Size = new System.Drawing.Size(87, 19);
            this.checkSmtpEnableSsl.TabIndex = 4;
            this.checkSmtpEnableSsl.Text = "Enable SSL";
            this.checkSmtpEnableSsl.UseVisualStyleBackColor = true;
            //
            // checkProcessEmailAlarms
            //
            this.checkProcessEmailAlarms.AutoSize = true;
            this.checkProcessEmailAlarms.Location = new System.Drawing.Point(260, 47);
            this.checkProcessEmailAlarms.Name = "checkProcessEmailAlarms";
            this.checkProcessEmailAlarms.Size = new System.Drawing.Size(137, 19);
            this.checkProcessEmailAlarms.TabIndex = 4;
            this.checkProcessEmailAlarms.Text = "Process Email alarms";
            this.checkProcessEmailAlarms.UseVisualStyleBackColor = true;
            //
            // labelSmtpFromAddress
            //
            this.labelSmtpFromAddress.AutoSize = true;
            this.labelSmtpFromAddress.Location = new System.Drawing.Point(9, 80);
            this.labelSmtpFromAddress.Name = "labelSmtpFromAddress";
            this.labelSmtpFromAddress.Size = new System.Drawing.Size(83, 15);
            this.labelSmtpFromAddress.TabIndex = 5;
            this.labelSmtpFromAddress.Text = "From address:";
            //
            // textSmtpFromAddress
            //
            this.textSmtpFromAddress.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textSmtpFromAddress.Location = new System.Drawing.Point(127, 76);
            this.textSmtpFromAddress.Name = "textSmtpFromAddress";
            this.textSmtpFromAddress.Size = new System.Drawing.Size(337, 23);
            this.textSmtpFromAddress.TabIndex = 6;
            //
            // labelSmtpFromDisplayName
            //
            this.labelSmtpFromDisplayName.AutoSize = true;
            this.labelSmtpFromDisplayName.Location = new System.Drawing.Point(9, 109);
            this.labelSmtpFromDisplayName.Name = "labelSmtpFromDisplayName";
            this.labelSmtpFromDisplayName.Size = new System.Drawing.Size(72, 15);
            this.labelSmtpFromDisplayName.TabIndex = 7;
            this.labelSmtpFromDisplayName.Text = "From name:";
            //
            // textSmtpFromDisplayName
            //
            this.textSmtpFromDisplayName.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textSmtpFromDisplayName.Location = new System.Drawing.Point(127, 105);
            this.textSmtpFromDisplayName.Name = "textSmtpFromDisplayName";
            this.textSmtpFromDisplayName.Size = new System.Drawing.Size(337, 23);
            this.textSmtpFromDisplayName.TabIndex = 8;
            //
            // labelSmtpUsername
            //
            this.labelSmtpUsername.AutoSize = true;
            this.labelSmtpUsername.Location = new System.Drawing.Point(9, 138);
            this.labelSmtpUsername.Name = "labelSmtpUsername";
            this.labelSmtpUsername.Size = new System.Drawing.Size(64, 15);
            this.labelSmtpUsername.TabIndex = 9;
            this.labelSmtpUsername.Text = "Username:";
            //
            // textSmtpUsername
            //
            this.textSmtpUsername.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textSmtpUsername.Location = new System.Drawing.Point(127, 134);
            this.textSmtpUsername.Name = "textSmtpUsername";
            this.textSmtpUsername.Size = new System.Drawing.Size(337, 23);
            this.textSmtpUsername.TabIndex = 10;
            //
            // labelSmtpPassword
            //
            this.labelSmtpPassword.AutoSize = true;
            this.labelSmtpPassword.Location = new System.Drawing.Point(9, 167);
            this.labelSmtpPassword.Name = "labelSmtpPassword";
            this.labelSmtpPassword.Size = new System.Drawing.Size(60, 15);
            this.labelSmtpPassword.TabIndex = 11;
            this.labelSmtpPassword.Text = "Password:";
            //
            // textSmtpPassword
            //
            this.textSmtpPassword.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textSmtpPassword.Location = new System.Drawing.Point(127, 163);
            this.textSmtpPassword.Name = "textSmtpPassword";
            this.textSmtpPassword.Size = new System.Drawing.Size(337, 23);
            this.textSmtpPassword.TabIndex = 12;
            this.textSmtpPassword.UseSystemPasswordChar = true;
            //
            // labelTestEmailTo
            //
            this.labelTestEmailTo.AutoSize = true;
            this.labelTestEmailTo.Location = new System.Drawing.Point(9, 201);
            this.labelTestEmailTo.Name = "labelTestEmailTo";
            this.labelTestEmailTo.Size = new System.Drawing.Size(107, 15);
            this.labelTestEmailTo.TabIndex = 13;
            this.labelTestEmailTo.Text = "Send test email to:";
            //
            // textTestEmailTo
            //
            this.textTestEmailTo.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textTestEmailTo.Location = new System.Drawing.Point(127, 197);
            this.textTestEmailTo.Name = "textTestEmailTo";
            this.textTestEmailTo.Size = new System.Drawing.Size(244, 23);
            this.textTestEmailTo.TabIndex = 14;
            //
            // buttonTestSmtp
            //
            this.buttonTestSmtp.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonTestSmtp.Location = new System.Drawing.Point(379, 196);
            this.buttonTestSmtp.Name = "buttonTestSmtp";
            this.buttonTestSmtp.Size = new System.Drawing.Size(85, 25);
            this.buttonTestSmtp.TabIndex = 15;
            this.buttonTestSmtp.Text = "&Test";
            this.buttonTestSmtp.UseVisualStyleBackColor = true;
            this.buttonTestSmtp.Click += new System.EventHandler(this.buttonTestSmtp_Click);
            // 
            // textAutosaveSeconds
            // 
            this.textAutosaveSeconds.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textAutosaveSeconds.Location = new System.Drawing.Point(313, 47);
            this.textAutosaveSeconds.Name = "textAutosaveSeconds";
            this.textAutosaveSeconds.Size = new System.Drawing.Size(151, 23);
            this.textAutosaveSeconds.TabIndex = 5;
            // 
            // textAlarmSeconds
            // 
            this.textAlarmSeconds.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textAlarmSeconds.Location = new System.Drawing.Point(313, 12);
            this.textAlarmSeconds.Name = "textAlarmSeconds";
            this.textAlarmSeconds.Size = new System.Drawing.Size(151, 23);
            this.textAlarmSeconds.TabIndex = 2;
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(198, 51);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(105, 15);
            this.label2.TabIndex = 4;
            this.label2.Text = "Autosave seconds:";
            this.label2.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // labelAlarmSeconds
            // 
            this.labelAlarmSeconds.AutoSize = true;
            this.labelAlarmSeconds.Location = new System.Drawing.Point(198, 16);
            this.labelAlarmSeconds.Name = "labelAlarmSeconds";
            this.labelAlarmSeconds.Size = new System.Drawing.Size(88, 15);
            this.labelAlarmSeconds.TabIndex = 1;
            this.labelAlarmSeconds.Text = "Alarm seconds:";
            this.labelAlarmSeconds.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // checkBackgroundWork
            // 
            this.checkBackgroundWork.AutoSize = true;
            this.checkBackgroundWork.Location = new System.Drawing.Point(13, 166);
            this.checkBackgroundWork.Name = "checkBackgroundWork";
            this.checkBackgroundWork.Size = new System.Drawing.Size(219, 19);
            this.checkBackgroundWork.TabIndex = 14;
            this.checkBackgroundWork.Text = "Background work on this computer";
            this.checkBackgroundWork.UseVisualStyleBackColor = true;            // 
            // checkAutoSaveActivated
            // 
            this.checkAutoSaveActivated.AutoSize = true;
            this.checkAutoSaveActivated.Location = new System.Drawing.Point(13, 51);
            this.checkAutoSaveActivated.Name = "checkAutoSaveActivated";
            this.checkAutoSaveActivated.Size = new System.Drawing.Size(158, 19);
            this.checkAutoSaveActivated.TabIndex = 3;
            this.checkAutoSaveActivated.Text = "Autosave notes activated";
            this.checkAutoSaveActivated.UseVisualStyleBackColor = true;
            // 
            // checkAlarmActivated
            // 
            this.checkAlarmActivated.AutoSize = true;
            this.checkAlarmActivated.Location = new System.Drawing.Point(13, 16);
            this.checkAlarmActivated.Name = "checkAlarmActivated";
            this.checkAlarmActivated.Size = new System.Drawing.Size(109, 19);
            this.checkAlarmActivated.TabIndex = 0;
            this.checkAlarmActivated.Text = "Alarm activated";
            this.checkAlarmActivated.UseVisualStyleBackColor = true;
            // 
            // labelColorMode
            //
            this.labelColorMode.AutoSize = true;
            this.labelColorMode.Location = new System.Drawing.Point(13, 88);
            this.labelColorMode.Name = "labelColorMode";
            this.labelColorMode.Size = new System.Drawing.Size(71, 15);
            this.labelColorMode.TabIndex = 10;
            this.labelColorMode.Text = "Color mode:";
            this.labelColorMode.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // comboColorMode
            //
            this.comboColorMode.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboColorMode.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.comboColorMode.Location = new System.Drawing.Point(95, 85);
            this.comboColorMode.Name = "comboColorMode";
            this.comboColorMode.Size = new System.Drawing.Size(369, 23);
            this.comboColorMode.TabIndex = 11;
            //
            // labelAuthenticationMode
            //
            this.labelAuthenticationMode.AutoSize = true;
            this.labelAuthenticationMode.Location = new System.Drawing.Point(13, 128);
            this.labelAuthenticationMode.Name = "labelAuthenticationMode";
            this.labelAuthenticationMode.Size = new System.Drawing.Size(51, 15);
            this.labelAuthenticationMode.TabIndex = 12;
            this.labelAuthenticationMode.Text = "Sign in:";
            this.labelAuthenticationMode.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // comboAuthenticationMode
            //
            this.comboAuthenticationMode.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboAuthenticationMode.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.comboAuthenticationMode.Location = new System.Drawing.Point(95, 124);
            this.comboAuthenticationMode.Name = "comboAuthenticationMode";
            this.comboAuthenticationMode.Size = new System.Drawing.Size(369, 23);
            this.comboAuthenticationMode.TabIndex = 13;
            //
            // labelUiLanguage
            //
            this.labelUiLanguage.AutoSize = true;
            this.labelUiLanguage.Location = new System.Drawing.Point(13, 204);
            this.labelUiLanguage.Name = "labelUiLanguage";
            this.labelUiLanguage.Size = new System.Drawing.Size(62, 15);
            this.labelUiLanguage.TabIndex = 15;
            this.labelUiLanguage.Text = "Language:";
            this.labelUiLanguage.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // comboUiLanguage
            //
            this.comboUiLanguage.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboUiLanguage.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.comboUiLanguage.Location = new System.Drawing.Point(95, 200);
            this.comboUiLanguage.Name = "comboUiLanguage";
            this.comboUiLanguage.Size = new System.Drawing.Size(369, 23);
            this.comboUiLanguage.TabIndex = 16;
            //
            // tabChatRoomOptions
            //
            this.tabChatRoomOptions.Controls.Add(this.labelChatHubUrl);
            this.tabChatRoomOptions.Controls.Add(this.textChatHubUrl);
            this.tabChatRoomOptions.Controls.Add(this.labelChatHubUrlHelp);
            this.tabChatRoomOptions.Controls.Add(this.labelChatUserName);
            this.tabChatRoomOptions.Controls.Add(this.textChatUserName);
            this.tabChatRoomOptions.Controls.Add(this.labelChatPassword);
            this.tabChatRoomOptions.Controls.Add(this.textChatPassword);
            this.tabChatRoomOptions.Controls.Add(this.buttonChatSignIn);
            this.tabChatRoomOptions.Controls.Add(this.buttonChatSignOut);
            this.tabChatRoomOptions.Controls.Add(this.labelChatStatus);
            this.tabChatRoomOptions.Location = new System.Drawing.Point(4, 24);
            this.tabChatRoomOptions.Name = "tabChatRoomOptions";
            this.tabChatRoomOptions.Padding = new System.Windows.Forms.Padding(3);
            this.tabChatRoomOptions.Size = new System.Drawing.Size(477, 240);
            this.tabChatRoomOptions.TabIndex = 2;
            this.tabChatRoomOptions.Text = "Chat room";
            this.tabChatRoomOptions.UseVisualStyleBackColor = true;
            //
            // labelChatHubUrl
            //
            this.labelChatHubUrl.AutoSize = true;
            this.labelChatHubUrl.Location = new System.Drawing.Point(9, 16);
            this.labelChatHubUrl.Name = "labelChatHubUrl";
            this.labelChatHubUrl.Size = new System.Drawing.Size(76, 15);
            this.labelChatHubUrl.TabIndex = 0;
            this.labelChatHubUrl.Text = "Chat hub url:";
            //
            // textChatHubUrl
            //
            this.textChatHubUrl.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textChatHubUrl.Location = new System.Drawing.Point(127, 12);
            this.textChatHubUrl.Name = "textChatHubUrl";
            this.textChatHubUrl.Size = new System.Drawing.Size(337, 23);
            this.textChatHubUrl.TabIndex = 1;
            //
            // labelChatHubUrlHelp
            //
            this.labelChatHubUrlHelp.AutoSize = true;
            this.labelChatHubUrlHelp.ForeColor = System.Drawing.SystemColors.GrayText;
            this.labelChatHubUrlHelp.Location = new System.Drawing.Point(127, 38);
            this.labelChatHubUrlHelp.Name = "labelChatHubUrlHelp";
            this.labelChatHubUrlHelp.Size = new System.Drawing.Size(270, 15);
            this.labelChatHubUrlHelp.TabIndex = 2;
            this.labelChatHubUrlHelp.Text = "A KNote Server, e.g. https://server/KNote/chathub";
            //
            // labelChatUserName
            //
            this.labelChatUserName.AutoSize = true;
            this.labelChatUserName.Location = new System.Drawing.Point(9, 70);
            this.labelChatUserName.Name = "labelChatUserName";
            this.labelChatUserName.Size = new System.Drawing.Size(66, 15);
            this.labelChatUserName.TabIndex = 3;
            this.labelChatUserName.Text = "User name:";
            //
            // textChatUserName
            //
            this.textChatUserName.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textChatUserName.Location = new System.Drawing.Point(127, 66);
            this.textChatUserName.Name = "textChatUserName";
            this.textChatUserName.Size = new System.Drawing.Size(337, 23);
            this.textChatUserName.TabIndex = 4;
            //
            // labelChatPassword
            //
            this.labelChatPassword.AutoSize = true;
            this.labelChatPassword.Location = new System.Drawing.Point(9, 99);
            this.labelChatPassword.Name = "labelChatPassword";
            this.labelChatPassword.Size = new System.Drawing.Size(60, 15);
            this.labelChatPassword.TabIndex = 5;
            this.labelChatPassword.Text = "Password:";
            //
            // textChatPassword
            //
            this.textChatPassword.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textChatPassword.Location = new System.Drawing.Point(127, 95);
            this.textChatPassword.Name = "textChatPassword";
            this.textChatPassword.Size = new System.Drawing.Size(337, 23);
            this.textChatPassword.TabIndex = 6;
            this.textChatPassword.UseSystemPasswordChar = true;
            //
            // buttonChatSignIn
            //
            this.buttonChatSignIn.Location = new System.Drawing.Point(127, 128);
            this.buttonChatSignIn.Name = "buttonChatSignIn";
            this.buttonChatSignIn.Size = new System.Drawing.Size(85, 25);
            this.buttonChatSignIn.TabIndex = 7;
            this.buttonChatSignIn.Text = "Sign &in";
            this.buttonChatSignIn.UseVisualStyleBackColor = true;
            this.buttonChatSignIn.Click += new System.EventHandler(this.buttonChatSignIn_Click);
            //
            // buttonChatSignOut
            //
            this.buttonChatSignOut.Location = new System.Drawing.Point(218, 128);
            this.buttonChatSignOut.Name = "buttonChatSignOut";
            this.buttonChatSignOut.Size = new System.Drawing.Size(85, 25);
            this.buttonChatSignOut.TabIndex = 8;
            this.buttonChatSignOut.Text = "Sign &out";
            this.buttonChatSignOut.UseVisualStyleBackColor = true;
            this.buttonChatSignOut.Click += new System.EventHandler(this.buttonChatSignOut_Click);
            //
            // labelChatStatus
            //
            this.labelChatStatus.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.labelChatStatus.Location = new System.Drawing.Point(9, 166);
            this.labelChatStatus.Name = "labelChatStatus";
            this.labelChatStatus.Size = new System.Drawing.Size(455, 60);
            this.labelChatStatus.TabIndex = 9;
            this.labelChatStatus.Text = "Not signed in.";
            //
            // OptionsEditorForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(497, 326);
            this.Controls.Add(this.buttonCancel);
            this.Controls.Add(this.buttonAccept);
            this.Controls.Add(this.panelForm);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.KeyPreview = true;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "OptionsEditorForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "KNote options";
            this.panelForm.ResumeLayout(false);
            this.tabOptions.ResumeLayout(false);
            this.tabGlobalOptions.ResumeLayout(false);
            this.tabGlobalOptions.PerformLayout();
            this.tabEmailOptions.ResumeLayout(false);
            this.tabEmailOptions.PerformLayout();
            this.tabChatRoomOptions.ResumeLayout(false);
            this.tabChatRoomOptions.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Button buttonCancel;
        private System.Windows.Forms.Button buttonAccept;
        private System.Windows.Forms.Panel panelForm;
        private System.Windows.Forms.TabControl tabOptions;
        private System.Windows.Forms.TabPage tabGlobalOptions;
        private System.Windows.Forms.TextBox textAutosaveSeconds;
        private System.Windows.Forms.TextBox textAlarmSeconds;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.Label labelAlarmSeconds;
        private System.Windows.Forms.CheckBox checkAutoSaveActivated;
        private System.Windows.Forms.CheckBox checkBackgroundWork;
        private System.Windows.Forms.CheckBox checkAlarmActivated;
        private OpenFileDialog openFileDialog;
        private System.Windows.Forms.TabPage tabChatRoomOptions;
        private Label labelChatHubUrl;
        private TextBox textChatHubUrl;
        private Label labelChatHubUrlHelp;
        private Label labelChatUserName;
        private TextBox textChatUserName;
        private Label labelChatPassword;
        private TextBox textChatPassword;
        private Button buttonChatSignIn;
        private Button buttonChatSignOut;
        private Label labelChatStatus;
        private Label labelColorMode;
        private ComboBox comboColorMode;
        private Label labelAuthenticationMode;
        private ComboBox comboAuthenticationMode;
        private Label labelUiLanguage;
        private ComboBox comboUiLanguage;
        private System.Windows.Forms.TabPage tabEmailOptions;
        private Label labelSmtpHost;
        private TextBox textSmtpHost;
        private Label labelSmtpPort;
        private TextBox textSmtpPort;
        private CheckBox checkSmtpEnableSsl;
        private CheckBox checkProcessEmailAlarms;
        private Label labelSmtpFromAddress;
        private TextBox textSmtpFromAddress;
        private Label labelSmtpFromDisplayName;
        private TextBox textSmtpFromDisplayName;
        private Label labelSmtpUsername;
        private TextBox textSmtpUsername;
        private Label labelSmtpPassword;
        private TextBox textSmtpPassword;
        private Label labelTestEmailTo;
        private TextBox textTestEmailTo;
        private Button buttonTestSmtp;
    }
}