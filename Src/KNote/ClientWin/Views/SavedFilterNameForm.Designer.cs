namespace KNote.ClientWin.Views
{
    partial class SavedFilterNameForm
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
            labelName = new Label();
            textName = new TextBox();
            labelHelp = new Label();
            buttonAccept = new Button();
            buttonCancel = new Button();
            SuspendLayout();
            //
            // labelName
            //
            labelName.AutoSize = true;
            labelName.Location = new Point(12, 16);
            labelName.Name = "labelName";
            labelName.Size = new Size(39, 15);
            labelName.TabIndex = 0;
            labelName.Text = "Name:";
            //
            // textName
            //
            textName.Location = new Point(64, 12);
            textName.MaxLength = 100;
            textName.Name = "textName";
            textName.Size = new Size(380, 23);
            textName.TabIndex = 1;
            //
            // labelHelp
            //
            labelHelp.AutoSize = true;
            labelHelp.ForeColor = SystemColors.GrayText;
            labelHelp.Location = new Point(64, 40);
            labelHelp.Name = "labelHelp";
            labelHelp.Size = new Size(300, 15);
            labelHelp.TabIndex = 2;
            labelHelp.Text = "Only you see it, in both apps.";
            //
            // buttonAccept
            //
            buttonAccept.Location = new Point(286, 70);
            buttonAccept.Name = "buttonAccept";
            buttonAccept.Size = new Size(76, 29);
            buttonAccept.TabIndex = 3;
            buttonAccept.Text = "&Save";
            buttonAccept.UseVisualStyleBackColor = true;
            buttonAccept.Click += buttonAccept_Click;
            //
            // buttonCancel
            //
            buttonCancel.DialogResult = DialogResult.Cancel;
            buttonCancel.Location = new Point(368, 70);
            buttonCancel.Name = "buttonCancel";
            buttonCancel.Size = new Size(76, 29);
            buttonCancel.TabIndex = 4;
            buttonCancel.Text = "C&ancel";
            buttonCancel.UseVisualStyleBackColor = true;
            //
            // SavedFilterNameForm
            //
            AcceptButton = buttonAccept;
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            CancelButton = buttonCancel;
            ClientSize = new Size(456, 111);
            Controls.Add(buttonCancel);
            Controls.Add(buttonAccept);
            Controls.Add(labelHelp);
            Controls.Add(textName);
            Controls.Add(labelName);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "SavedFilterNameForm";
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "New saved filter";
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label labelName;
        private TextBox textName;
        private Label labelHelp;
        private Button buttonAccept;
        private Button buttonCancel;
    }
}
