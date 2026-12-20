
namespace KNote.ClientWin.Views
{
    partial class NotesFilterParamForm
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
            this.panelForm = new System.Windows.Forms.Panel();
            this.labelModified = new System.Windows.Forms.Label();
            this.textModifiedFrom = new System.Windows.Forms.TextBox();
            this.buttonModifiedFrom = new System.Windows.Forms.Button();
            this.textModifiedTo = new System.Windows.Forms.TextBox();
            this.buttonModifiedTo = new System.Windows.Forms.Button();
            this.labelMeaningText = new System.Windows.Forms.Label();
            this.textMeaningText = new System.Windows.Forms.TextBox();
            this.listViewAttributes = new System.Windows.Forms.ListView();
            this.columnAttribute = new System.Windows.Forms.ColumnHeader();
            this.columnValue = new System.Windows.Forms.ColumnHeader();
            this.buttonRemoveAttribute = new System.Windows.Forms.Button();
            this.buttonAddAttribute = new System.Windows.Forms.Button();
            this.labelAttributes = new System.Windows.Forms.Label();
            this.buttonFolderSelect = new System.Windows.Forms.Button();
            this.buttonFolderClear = new System.Windows.Forms.Button();
            this.textFolder = new System.Windows.Forms.TextBox();
            this.labelFolder = new System.Windows.Forms.Label();
            this.checkIncludeChildFolders = new System.Windows.Forms.CheckBox();
            this.comboNoteType = new System.Windows.Forms.ComboBox();
            this.labelNoteType = new System.Windows.Forms.Label();
            this.textTags = new System.Windows.Forms.TextBox();
            this.labelTags = new System.Windows.Forms.Label();
            this.textDescription = new System.Windows.Forms.TextBox();
            this.checkDescriptionInTasks = new System.Windows.Forms.CheckBox();
            this.checkDescriptionInResources = new System.Windows.Forms.CheckBox();
            this.labelDescription = new System.Windows.Forms.Label();
            this.textTopic = new System.Windows.Forms.TextBox();
            this.labelTopic = new System.Windows.Forms.Label();
            this.comboRepositories = new System.Windows.Forms.ComboBox();
            this.labelRepository = new System.Windows.Forms.Label();
            this.labelSavedFilters = new System.Windows.Forms.Label();
            this.buttonSaveFilter = new System.Windows.Forms.Button();
            this.buttonSaveAsNewFilter = new System.Windows.Forms.Button();
            this.buttonMoreFilter = new System.Windows.Forms.Button();
            this.comboSavedFilters = new System.Windows.Forms.ComboBox();
            this.labelHelp = new System.Windows.Forms.Label();
            this.pictureBox1 = new System.Windows.Forms.PictureBox();
            this.buttonClean = new System.Windows.Forms.Button();
            this.buttonFilter = new System.Windows.Forms.Button();
            this.panelBottom = new System.Windows.Forms.Panel();
            this.buttonCancel = new System.Windows.Forms.Button();
            this.buttonAccept = new System.Windows.Forms.Button();
            this.panelForm.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).BeginInit();
            this.panelBottom.SuspendLayout();
            this.SuspendLayout();
            //
            // panelForm
            //
            this.panelForm.Controls.Add(this.labelModified);
            this.panelForm.Controls.Add(this.textModifiedFrom);
            this.panelForm.Controls.Add(this.buttonModifiedFrom);
            this.panelForm.Controls.Add(this.textModifiedTo);
            this.panelForm.Controls.Add(this.buttonModifiedTo);
            this.panelForm.Controls.Add(this.labelMeaningText);
            this.panelForm.Controls.Add(this.textMeaningText);
            this.panelForm.Controls.Add(this.listViewAttributes);
            this.panelForm.Controls.Add(this.buttonRemoveAttribute);
            this.panelForm.Controls.Add(this.buttonAddAttribute);
            this.panelForm.Controls.Add(this.labelAttributes);
            this.panelForm.Controls.Add(this.buttonFolderSelect);
            this.panelForm.Controls.Add(this.buttonFolderClear);
            this.panelForm.Controls.Add(this.textFolder);
            this.panelForm.Controls.Add(this.labelFolder);
            this.panelForm.Controls.Add(this.checkIncludeChildFolders);
            this.panelForm.Controls.Add(this.comboNoteType);
            this.panelForm.Controls.Add(this.labelNoteType);
            this.panelForm.Controls.Add(this.textTags);
            this.panelForm.Controls.Add(this.labelTags);
            this.panelForm.Controls.Add(this.textDescription);
            this.panelForm.Controls.Add(this.checkDescriptionInTasks);
            this.panelForm.Controls.Add(this.checkDescriptionInResources);
            this.panelForm.Controls.Add(this.labelDescription);
            this.panelForm.Controls.Add(this.textTopic);
            this.panelForm.Controls.Add(this.labelTopic);
            this.panelForm.Controls.Add(this.comboSavedFilters);
            this.panelForm.Controls.Add(this.buttonMoreFilter);
            this.panelForm.Controls.Add(this.buttonSaveAsNewFilter);
            this.panelForm.Controls.Add(this.buttonSaveFilter);
            this.panelForm.Controls.Add(this.labelSavedFilters);
            this.panelForm.Controls.Add(this.comboRepositories);
            this.panelForm.Controls.Add(this.labelRepository);
            this.panelForm.Controls.Add(this.labelHelp);
            this.panelForm.Controls.Add(this.pictureBox1);
            this.panelForm.Controls.Add(this.buttonClean);
            this.panelForm.Controls.Add(this.buttonFilter);
            this.panelForm.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panelForm.Location = new System.Drawing.Point(0, 0);
            this.panelForm.Name = "panelForm";
            this.panelForm.Size = new System.Drawing.Size(437, 711);
            this.panelForm.TabIndex = 0;
            //
            // listViewAttributes
            //
            this.listViewAttributes.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.listViewAttributes.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] {
            this.columnAttribute,
            this.columnValue});
            this.listViewAttributes.FullRowSelect = true;
            this.listViewAttributes.HideSelection = false;
            this.listViewAttributes.Location = new System.Drawing.Point(7, 545);
            this.listViewAttributes.MultiSelect = false;
            this.listViewAttributes.Name = "listViewAttributes";
            this.listViewAttributes.Size = new System.Drawing.Size(424, 95);
            this.listViewAttributes.TabIndex = 27;
            this.listViewAttributes.UseCompatibleStateImageBehavior = false;
            this.listViewAttributes.View = System.Windows.Forms.View.Details;
            //
            // labelModified
            //
            this.labelModified.AutoSize = true;
            this.labelModified.Location = new System.Drawing.Point(7, 487);
            this.labelModified.Name = "labelModified";
            this.labelModified.Size = new System.Drawing.Size(103, 15);
            this.labelModified.TabIndex = 30;
            this.labelModified.Text = "Modified between:";
            //
            // textModifiedFrom
            //
            this.textModifiedFrom.Location = new System.Drawing.Point(121, 483);
            this.textModifiedFrom.Name = "textModifiedFrom";
            this.textModifiedFrom.Size = new System.Drawing.Size(120, 23);
            this.textModifiedFrom.TabIndex = 31;
            //
            // buttonModifiedFrom
            //
            this.buttonModifiedFrom.Location = new System.Drawing.Point(243, 483);
            this.buttonModifiedFrom.Name = "buttonModifiedFrom";
            this.buttonModifiedFrom.Size = new System.Drawing.Size(27, 23);
            this.buttonModifiedFrom.TabIndex = 32;
            this.buttonModifiedFrom.Text = "...";
            this.buttonModifiedFrom.UseVisualStyleBackColor = true;
            this.buttonModifiedFrom.Click += new System.EventHandler(this.buttonModifiedFrom_Click);
            //
            // textModifiedTo
            //
            this.textModifiedTo.Location = new System.Drawing.Point(282, 483);
            this.textModifiedTo.Name = "textModifiedTo";
            this.textModifiedTo.Size = new System.Drawing.Size(120, 23);
            this.textModifiedTo.TabIndex = 33;
            //
            // buttonModifiedTo
            //
            this.buttonModifiedTo.Location = new System.Drawing.Point(404, 483);
            this.buttonModifiedTo.Name = "buttonModifiedTo";
            this.buttonModifiedTo.Size = new System.Drawing.Size(27, 23);
            this.buttonModifiedTo.TabIndex = 34;
            this.buttonModifiedTo.Text = "...";
            this.buttonModifiedTo.UseVisualStyleBackColor = true;
            this.buttonModifiedTo.Click += new System.EventHandler(this.buttonModifiedTo_Click);
            //
            // labelMeaningText
            //
            this.labelMeaningText.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
            this.labelMeaningText.AutoSize = true;
            this.labelMeaningText.Location = new System.Drawing.Point(7, 648);
            this.labelMeaningText.Name = "labelMeaningText";
            this.labelMeaningText.Size = new System.Drawing.Size(80, 15);
            this.labelMeaningText.TabIndex = 28;
            this.labelMeaningText.Text = "Talks about…:";
            //
            // textMeaningText
            //
            this.textMeaningText.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textMeaningText.Location = new System.Drawing.Point(7, 666);
            this.textMeaningText.MaxLength = 1000;
            this.textMeaningText.Name = "textMeaningText";
            this.textMeaningText.Size = new System.Drawing.Size(424, 23);
            this.textMeaningText.TabIndex = 29;
            //
            // columnAttribute
            //
            this.columnAttribute.Text = "Attribute";
            this.columnAttribute.Width = 200;
            //
            // columnValue
            //
            this.columnValue.Text = "Value";
            this.columnValue.Width = 204;
            //
            // buttonRemoveAttribute
            //
            this.buttonRemoveAttribute.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonRemoveAttribute.Location = new System.Drawing.Point(401, 518);
            this.buttonRemoveAttribute.Name = "buttonRemoveAttribute";
            this.buttonRemoveAttribute.Size = new System.Drawing.Size(27, 23);
            this.buttonRemoveAttribute.TabIndex = 26;
            this.buttonRemoveAttribute.UseVisualStyleBackColor = true;
            this.buttonRemoveAttribute.Click += new System.EventHandler(this.buttonRemoveAttribute_Click);
            //
            // buttonAddAttribute
            //
            this.buttonAddAttribute.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonAddAttribute.Location = new System.Drawing.Point(373, 518);
            this.buttonAddAttribute.Name = "buttonAddAttribute";
            this.buttonAddAttribute.Size = new System.Drawing.Size(27, 23);
            this.buttonAddAttribute.TabIndex = 25;
            this.buttonAddAttribute.UseVisualStyleBackColor = true;
            this.buttonAddAttribute.Click += new System.EventHandler(this.buttonAddAttribute_Click);
            //
            // labelAttributes
            //
            this.labelAttributes.AutoSize = true;
            this.labelAttributes.Location = new System.Drawing.Point(7, 522);
            this.labelAttributes.Name = "labelAttributes";
            this.labelAttributes.Size = new System.Drawing.Size(67, 15);
            this.labelAttributes.TabIndex = 24;
            this.labelAttributes.Text = "Attributes:";
            //
            // buttonFolderSelect
            //
            this.buttonFolderSelect.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonFolderSelect.Location = new System.Drawing.Point(401, 427);
            this.buttonFolderSelect.Name = "buttonFolderSelect";
            this.buttonFolderSelect.Size = new System.Drawing.Size(27, 26);
            this.buttonFolderSelect.TabIndex = 22;
            this.buttonFolderSelect.Text = "...";
            this.buttonFolderSelect.UseVisualStyleBackColor = true;
            this.buttonFolderSelect.Click += new System.EventHandler(this.buttonFolderSelect_Click);
            //
            // buttonFolderClear
            //
            this.buttonFolderClear.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonFolderClear.Location = new System.Drawing.Point(369, 427);
            this.buttonFolderClear.Name = "buttonFolderClear";
            this.buttonFolderClear.Size = new System.Drawing.Size(27, 26);
            this.buttonFolderClear.TabIndex = 21;
            this.buttonFolderClear.Text = "X";
            this.buttonFolderClear.UseVisualStyleBackColor = true;
            this.buttonFolderClear.Click += new System.EventHandler(this.buttonFolderClear_Click);
            //
            // textFolder
            //
            this.textFolder.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textFolder.Enabled = false;
            this.textFolder.Location = new System.Drawing.Point(7, 429);
            this.textFolder.Name = "textFolder";
            this.textFolder.Size = new System.Drawing.Size(357, 23);
            this.textFolder.TabIndex = 20;
            //
            // checkIncludeChildFolders
            //
            this.checkIncludeChildFolders.AutoSize = true;
            this.checkIncludeChildFolders.Enabled = false;
            this.checkIncludeChildFolders.Location = new System.Drawing.Point(7, 458);
            this.checkIncludeChildFolders.Name = "checkIncludeChildFolders";
            this.checkIncludeChildFolders.Size = new System.Drawing.Size(105, 19);
            this.checkIncludeChildFolders.TabIndex = 23;
            this.checkIncludeChildFolders.Text = "Include subfolders";
            this.checkIncludeChildFolders.UseVisualStyleBackColor = true;
            //
            // labelFolder
            //
            this.labelFolder.AutoSize = true;
            this.labelFolder.Location = new System.Drawing.Point(7, 411);
            this.labelFolder.Name = "labelFolder";
            this.labelFolder.Size = new System.Drawing.Size(45, 15);
            this.labelFolder.TabIndex = 19;
            this.labelFolder.Text = "Folder:";
            //
            // comboNoteType
            //
            this.comboNoteType.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.comboNoteType.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboNoteType.FormattingEnabled = true;
            this.comboNoteType.Location = new System.Drawing.Point(7, 380);
            this.comboNoteType.Name = "comboNoteType";
            this.comboNoteType.Size = new System.Drawing.Size(424, 23);
            this.comboNoteType.TabIndex = 18;
            //
            // labelNoteType
            //
            this.labelNoteType.AutoSize = true;
            this.labelNoteType.Location = new System.Drawing.Point(7, 362);
            this.labelNoteType.Name = "labelNoteType";
            this.labelNoteType.Size = new System.Drawing.Size(68, 15);
            this.labelNoteType.TabIndex = 17;
            this.labelNoteType.Text = "Note type:";
            //
            // textTags
            //
            this.textTags.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textTags.Location = new System.Drawing.Point(7, 331);
            this.textTags.Name = "textTags";
            this.textTags.Size = new System.Drawing.Size(424, 23);
            this.textTags.TabIndex = 16;
            //
            // labelTags
            //
            this.labelTags.AutoSize = true;
            this.labelTags.Location = new System.Drawing.Point(7, 313);
            this.labelTags.Name = "labelTags";
            this.labelTags.Size = new System.Drawing.Size(35, 15);
            this.labelTags.TabIndex = 15;
            this.labelTags.Text = "Tags:";
            //
            // textDescription
            //
            this.textDescription.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textDescription.Location = new System.Drawing.Point(7, 258);
            this.textDescription.Name = "textDescription";
            this.textDescription.Size = new System.Drawing.Size(424, 23);
            this.textDescription.TabIndex = 14;
            // 
            // checkDescriptionInTasks
            // 
            this.checkDescriptionInTasks.AutoSize = true;
            this.checkDescriptionInTasks.Location = new System.Drawing.Point(7, 285);
            this.checkDescriptionInTasks.Name = "checkDescriptionInTasks";
            this.checkDescriptionInTasks.Size = new System.Drawing.Size(145, 19);
            this.checkDescriptionInTasks.TabIndex = 35;
            this.checkDescriptionInTasks.Text = "Also in the note tasks";
            this.checkDescriptionInTasks.UseVisualStyleBackColor = true;
            // 
            // checkDescriptionInResources
            // 
            this.checkDescriptionInResources.AutoSize = true;
            this.checkDescriptionInResources.Location = new System.Drawing.Point(170, 285);
            this.checkDescriptionInResources.Name = "checkDescriptionInResources";
            this.checkDescriptionInResources.Size = new System.Drawing.Size(145, 19);
            this.checkDescriptionInResources.TabIndex = 36;
            this.checkDescriptionInResources.Text = "Also in the resources";
            this.checkDescriptionInResources.UseVisualStyleBackColor = true;
            //
            // labelDescription
            //
            this.labelDescription.AutoSize = true;
            this.labelDescription.Location = new System.Drawing.Point(7, 240);
            this.labelDescription.Name = "labelDescription";
            this.labelDescription.Size = new System.Drawing.Size(72, 15);
            this.labelDescription.TabIndex = 13;
            this.labelDescription.Text = "Description:";
            //
            // textTopic
            //
            this.textTopic.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.textTopic.Location = new System.Drawing.Point(7, 209);
            this.textTopic.Name = "textTopic";
            this.textTopic.Size = new System.Drawing.Size(424, 23);
            this.textTopic.TabIndex = 12;
            //
            // labelTopic
            //
            this.labelTopic.AutoSize = true;
            this.labelTopic.Location = new System.Drawing.Point(7, 191);
            this.labelTopic.Name = "labelTopic";
            this.labelTopic.Size = new System.Drawing.Size(41, 15);
            this.labelTopic.TabIndex = 11;
            this.labelTopic.Text = "Topic:";
            //
            // comboRepositories
            //
            this.comboRepositories.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.comboRepositories.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboRepositories.FormattingEnabled = true;
            this.comboRepositories.Location = new System.Drawing.Point(5, 103);
            this.comboRepositories.Name = "comboRepositories";
            this.comboRepositories.Size = new System.Drawing.Size(424, 23);
            this.comboRepositories.TabIndex = 5;
            this.comboRepositories.SelectedIndexChanged += new System.EventHandler(this.comboRepositories_SelectedIndexChanged);
            //
            // labelSavedFilters
            //
            this.labelSavedFilters.AutoSize = true;
            this.labelSavedFilters.Location = new System.Drawing.Point(7, 140);
            this.labelSavedFilters.Name = "labelSavedFilters";
            this.labelSavedFilters.Size = new System.Drawing.Size(74, 15);
            this.labelSavedFilters.TabIndex = 6;
            this.labelSavedFilters.Text = "Saved filters:";
            //
            // buttonSaveFilter
            //
            this.buttonSaveFilter.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonSaveFilter.Location = new System.Drawing.Point(226, 133);
            this.buttonSaveFilter.Name = "buttonSaveFilter";
            this.buttonSaveFilter.Size = new System.Drawing.Size(56, 25);
            this.buttonSaveFilter.TabIndex = 8;
            this.buttonSaveFilter.Text = "Save";
            this.buttonSaveFilter.UseVisualStyleBackColor = true;
            this.buttonSaveFilter.Click += new System.EventHandler(this.buttonSaveFilter_Click);
            //
            // buttonSaveAsNewFilter
            //
            this.buttonSaveAsNewFilter.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonSaveAsNewFilter.Location = new System.Drawing.Point(286, 133);
            this.buttonSaveAsNewFilter.Name = "buttonSaveAsNewFilter";
            this.buttonSaveAsNewFilter.Size = new System.Drawing.Size(112, 25);
            this.buttonSaveAsNewFilter.TabIndex = 9;
            this.buttonSaveAsNewFilter.Text = "Save as new ...";
            this.buttonSaveAsNewFilter.UseVisualStyleBackColor = true;
            this.buttonSaveAsNewFilter.Click += new System.EventHandler(this.buttonSaveAsNewFilter_Click);
            //
            // buttonMoreFilter
            //
            this.buttonMoreFilter.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonMoreFilter.Location = new System.Drawing.Point(402, 133);
            this.buttonMoreFilter.Name = "buttonMoreFilter";
            this.buttonMoreFilter.Size = new System.Drawing.Size(27, 25);
            this.buttonMoreFilter.TabIndex = 10;
            this.buttonMoreFilter.Text = "";
            this.buttonMoreFilter.UseVisualStyleBackColor = true;
            this.buttonMoreFilter.Click += new System.EventHandler(this.buttonMoreFilter_Click);
            //
            // comboSavedFilters
            //
            this.comboSavedFilters.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.comboSavedFilters.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboSavedFilters.FormattingEnabled = true;
            this.comboSavedFilters.Location = new System.Drawing.Point(5, 161);
            this.comboSavedFilters.Name = "comboSavedFilters";
            this.comboSavedFilters.Size = new System.Drawing.Size(424, 23);
            this.comboSavedFilters.TabIndex = 7;
            this.comboSavedFilters.SelectionChangeCommitted += new System.EventHandler(this.comboSavedFilters_SelectionChangeCommitted);
            //
            // labelRepository
            //
            this.labelRepository.AutoSize = true;
            this.labelRepository.Location = new System.Drawing.Point(7, 85);
            this.labelRepository.Name = "labelRepository";
            this.labelRepository.Size = new System.Drawing.Size(66, 15);
            this.labelRepository.TabIndex = 4;
            this.labelRepository.Text = "Repository:";
            //
            // labelHelp
            //
            this.labelHelp.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.labelHelp.ForeColor = System.Drawing.SystemColors.GrayText;
            this.labelHelp.Location = new System.Drawing.Point(7, 49);
            this.labelHelp.Name = "labelHelp";
            this.labelHelp.Size = new System.Drawing.Size(423, 32);
            this.labelHelp.TabIndex = 3;
            this.labelHelp.Text = "Search notes matching all the criteria below (leave a field blank to ignore it)" +
    ".";
            //
            // pictureBox1
            //
            this.pictureBox1.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.pictureBox1.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.pictureBox1.Location = new System.Drawing.Point(5, 40);
            this.pictureBox1.Name = "pictureBox1";
            this.pictureBox1.Size = new System.Drawing.Size(425, 1);
            this.pictureBox1.TabIndex = 2;
            this.pictureBox1.TabStop = false;
            //
            // buttonClean
            //
            this.buttonClean.Location = new System.Drawing.Point(7, 9);
            this.buttonClean.Name = "buttonClean";
            this.buttonClean.Size = new System.Drawing.Size(65, 27);
            this.buttonClean.TabIndex = 0;
            this.buttonClean.Text = "&Clean";
            this.buttonClean.UseVisualStyleBackColor = true;
            this.buttonClean.Click += new System.EventHandler(this.buttonClean_Click);
            //
            // buttonFilter
            //
            this.buttonFilter.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonFilter.Location = new System.Drawing.Point(301, 9);
            this.buttonFilter.Name = "buttonFilter";
            this.buttonFilter.Size = new System.Drawing.Size(130, 27);
            this.buttonFilter.TabIndex = 1;
            this.buttonFilter.Text = "&Apply filter";
            this.buttonFilter.UseVisualStyleBackColor = true;
            this.buttonFilter.Click += new System.EventHandler(this.buttonFilter_Click);
            //
            // panelBottom
            //
            this.panelBottom.Controls.Add(this.buttonCancel);
            this.panelBottom.Controls.Add(this.buttonAccept);
            this.panelBottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.panelBottom.Location = new System.Drawing.Point(0, 711);
            this.panelBottom.Name = "panelBottom";
            this.panelBottom.Size = new System.Drawing.Size(437, 50);
            this.panelBottom.TabIndex = 1;
            //
            // buttonCancel
            //
            this.buttonCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonCancel.Location = new System.Drawing.Point(347, 11);
            this.buttonCancel.Name = "buttonCancel";
            this.buttonCancel.Size = new System.Drawing.Size(81, 29);
            this.buttonCancel.TabIndex = 1;
            this.buttonCancel.Text = "&Cancel";
            this.buttonCancel.UseVisualStyleBackColor = true;
            this.buttonCancel.Click += new System.EventHandler(this.buttonCancel_Click);
            //
            // buttonAccept
            //
            this.buttonAccept.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonAccept.Location = new System.Drawing.Point(260, 11);
            this.buttonAccept.Name = "buttonAccept";
            this.buttonAccept.Size = new System.Drawing.Size(81, 29);
            this.buttonAccept.TabIndex = 0;
            this.buttonAccept.Text = "&Accept";
            this.buttonAccept.UseVisualStyleBackColor = true;
            this.buttonAccept.Click += new System.EventHandler(this.buttonAccept_Click);
            //
            // NotesFilterParamForm
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(437, 761);
            this.Controls.Add(this.panelForm);
            this.Controls.Add(this.panelBottom);
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "NotesFilterParamForm";
            this.Text = "Filter parameters";
            this.panelForm.ResumeLayout(false);
            this.panelForm.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.pictureBox1)).EndInit();
            this.panelBottom.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Panel panelForm;
        private System.Windows.Forms.Label labelModified;
        private System.Windows.Forms.TextBox textModifiedFrom;
        private System.Windows.Forms.Button buttonModifiedFrom;
        private System.Windows.Forms.TextBox textModifiedTo;
        private System.Windows.Forms.Button buttonModifiedTo;
        private System.Windows.Forms.Label labelMeaningText;
        private System.Windows.Forms.TextBox textMeaningText;
        private System.Windows.Forms.Button buttonClean;
        private System.Windows.Forms.Button buttonFilter;
        private System.Windows.Forms.PictureBox pictureBox1;
        private System.Windows.Forms.Label labelHelp;
        private System.Windows.Forms.Label labelRepository;
        private System.Windows.Forms.Label labelSavedFilters;
        private System.Windows.Forms.ComboBox comboSavedFilters;
        private System.Windows.Forms.Button buttonSaveFilter;
        private System.Windows.Forms.Button buttonSaveAsNewFilter;
        private System.Windows.Forms.Button buttonMoreFilter;
        private System.Windows.Forms.ComboBox comboRepositories;
        private System.Windows.Forms.Label labelTopic;
        private System.Windows.Forms.TextBox textTopic;
        private System.Windows.Forms.Label labelDescription;
        private System.Windows.Forms.TextBox textDescription;
        private System.Windows.Forms.CheckBox checkDescriptionInTasks;
        private System.Windows.Forms.CheckBox checkDescriptionInResources;
        private System.Windows.Forms.Label labelTags;
        private System.Windows.Forms.TextBox textTags;
        private System.Windows.Forms.Label labelNoteType;
        private System.Windows.Forms.ComboBox comboNoteType;
        private System.Windows.Forms.Label labelFolder;
        private System.Windows.Forms.TextBox textFolder;
        private System.Windows.Forms.Button buttonFolderClear;
        private System.Windows.Forms.Button buttonFolderSelect;
        private System.Windows.Forms.CheckBox checkIncludeChildFolders;
        private System.Windows.Forms.Label labelAttributes;
        private System.Windows.Forms.Button buttonAddAttribute;
        private System.Windows.Forms.Button buttonRemoveAttribute;
        private System.Windows.Forms.ListView listViewAttributes;
        private System.Windows.Forms.ColumnHeader columnAttribute;
        private System.Windows.Forms.ColumnHeader columnValue;
        private System.Windows.Forms.Panel panelBottom;
        private System.Windows.Forms.Button buttonCancel;
        private System.Windows.Forms.Button buttonAccept;
    }
}
