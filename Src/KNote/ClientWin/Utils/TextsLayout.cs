namespace KNote.ClientWin.Utils;

/// <summary>
/// Room for the texts of a form of the Designer in the languages that need more than English (Docs/Dev/Localizacion.md): a label that
/// would go under its field moves the column of fields, a button grows with its text, and the window grows with them. It is called
/// after ApplyTexts, once the form is scaled. What already fits, as the English texts do, stays where the Designer put it; only the texts
/// beside a field of one line (or a label beside its radio buttons or its check box) are centered on it.
/// </summary>
public static class TextsLayout
{
    /// <summary>Makes room in the containers (the panel or the tabs with the controls) and widens the form by what they need.</summary>
    public static void FitWindow(Form form, params Control[] containers)
    {
        var extra = containers.Max(Fit);
        if (extra > 0)
            form.ClientSize = new Size(form.ClientSize.Width + extra, form.ClientSize.Height);
    }

    /// <summary>Makes room in a container and returns how much wider it has to be (nothing, when the caller can't widen it).</summary>
    public static int Fit(Control container)
    {
        var controls = container.Controls.Cast<Control>().Where(c => c.Dock == DockStyle.None).ToList();
        if (controls.Count == 0)
            return 0;

        var designed = controls.ToDictionary(c => c, c => c.Bounds);
        var limit = controls.Where(c => !IsText(c)).Select(c => c.Right).DefaultIfEmpty(container.ClientSize.Width).Max();

        FitLabels(controls);
        FitButtons(controls);
        FitRightSide(controls);
        FitColumns(controls);
        CenterTexts(controls);

        // What the fields moved, and what goes beyond where the widest one ended.
        var extra = 0;
        foreach (var control in controls.Where(c => !OnlyRight(c)))
        {
            extra = Math.Max(extra, IsStretched(control) ? control.Left - designed[control].Left : RightOf(control) - limit);
            if (IsStretched(control) && IsText(control))
                extra = Math.Max(extra, RightOf(control) - limit);
        }

        // The ones that ended together still do.
        foreach (var control in controls.Where(c => extra > 0 && !OnlyRight(c) && !IsStretched(c) && !IsText(c) && Math.Abs(designed[c].Right - limit) <= Tolerance(c)))
        {
            if (control is Button)
                control.Left += limit + extra - control.Right;
            else
                control.Width += limit + extra - control.Right;
        }
        return extra;
    }

    /// <summary>
    /// Gives a text of several lines, directly in the form, the height it needs at its width: what is below goes down and the window
    /// grows by it. After FitWindow, which can make it wider.
    /// </summary>
    public static void FitWindowHeight(Form form, Label label)
    {
        var needed = TextRenderer.MeasureText(label.Text, label.Font, new Size(label.Width - label.Padding.Horizontal, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + label.Padding.Vertical;
        var extra = needed - label.Height;
        if (extra <= 0)
            return;

        var below = form.Controls.Cast<Control>()
            .Where(c => c != label && c.Dock == DockStyle.None && c.Top >= label.Bottom && !c.Anchor.HasFlag(AnchorStyles.Bottom)).ToList();
        label.Height += extra;
        foreach (var control in below)
            control.Top += extra;
        form.ClientSize = new Size(form.ClientSize.Width, form.ClientSize.Height + extra);
    }

    /// <summary>Makes wider the buttons whose text doesn't fit: the ones that the form places itself, before it does.</summary>
    public static void FitButtons(params Button[] buttons)
    {
        foreach (var button in buttons)
        {
            var width = WidthOf(button);
            if (OnlyRight(button))
                button.Left -= width - button.Width;
            button.Width = width;
        }
    }

    // The width it has, if its text (and its icon) fits.
    private static int WidthOf(Button button)
    {
        var needed = TextRenderer.MeasureText(button.Text, button.Font).Width + (button.Image?.Width ?? 0);
        return needed + button.LogicalToDeviceUnits(4) <= button.Width ? button.Width : needed + button.LogicalToDeviceUnits(16);
    }

    // The labels of a line with the size of the Designer.
    private static void FitLabels(List<Control> controls)
    {
        foreach (var label in controls.OfType<Label>().Where(l => !l.AutoSize && IsText(l)))
            label.Width = Math.Max(label.Width, TextRenderer.MeasureText(label.Text, label.Font).Width);
    }

    // The buttons of a column with the same width keep the same one.
    private static void FitButtons(List<Control> controls)
    {
        foreach (var column in controls.OfType<Button>().GroupBy(b => (b.Left, b.Width)).ToList())
        {
            var width = column.Max(WidthOf);
            foreach (var button in column.Where(b => b.Width < width))
            {
                if (OnlyRight(button))
                    button.Left -= width - button.Width;
                button.Width = width;
            }
        }
    }

    // Anchored to the right, from right to left: each one leaves its room to the one on its right.
    private static void FitRightSide(List<Control> controls)
    {
        foreach (var right in controls.Where(OnlyRight).OrderByDescending(c => c.Left).ToList())
        {
            foreach (var left in controls.Where(c => c != right && c.Left < right.Left && SameRow(c, right)))
            {
                var covered = RightOf(left) - right.Left;
                if (covered <= Tolerance(left))
                    continue;
                if (OnlyRight(left))
                    left.Left -= covered + Gap(left);
                else if (IsStretched(left) && !IsText(left))
                    left.Width -= covered + Gap(left);
            }
        }
    }

    // From left to right: a text that covers a field moves it, with its column and what each one has on its right.
    private static void FitColumns(List<Control> controls)
    {
        var movable = controls.Where(c => !OnlyRight(c)).ToList();
        for (var i = 0; i < movable.Count * 2; i++)
        {
            var found = (from text in movable.Where(c => IsText(c) || c is Button)
                         from field in movable
                         where field.Left > text.Left && SameRow(text, field) && RightOf(text) - field.Left > ToleranceOver(field)
                         orderby field.Left
                         select (Field: field, Move: RightOf(text) + Gap(text) - field.Left)).FirstOrDefault();
            if (found.Field == null)
                return;
            foreach (var control in WithItsColumn(movable, found.Field))
            {
                // Both at once: its anchors are taken from its bounds each time they change.
                var width = IsStretched(control) && !IsText(control) ? control.Width - found.Move : control.Width;
                control.SetBounds(control.Left + found.Move, control.Top, width, control.Height);
            }
        }
    }

    // Each text beside a field of one line, on its center (of the fields of its row, the nearest one). A label without a field, on the
    // radio button or the check box it goes with: at some scales of Windows their heights don't grow the same.
    private static void CenterTexts(List<Control> controls)
    {
        var fields = controls.Where(c => c is TextBox { Multiline: false } or ComboBox or UpDownBase or DateTimePicker).ToList();
        var choices = controls.Where(c => c is RadioButton or CheckBox && IsText(c)).ToList();
        foreach (var text in controls.Where(IsText).ToList())
        {
            var field = Nearest(fields, text) ?? (text is Label ? Nearest(choices, text) : null);
            if (field != null)
                text.CenterOnField(field);
        }

        static Control Nearest(List<Control> controls, Control text) => controls
            .Where(c => Math.Min(c.Bottom, text.Bottom) - Math.Max(c.Top, text.Top) > text.Height / 2)
            .MinBy(c => Math.Abs(c.Left - text.Left));
    }

    private static HashSet<Control> WithItsColumn(List<Control> controls, Control first)
    {
        var moved = new HashSet<Control> { first };
        var pending = new Queue<Control>(moved);
        while (pending.TryDequeue(out var control))
        {
            foreach (var other in controls.Where(c => Math.Abs(c.Left - control.Left) <= Tolerance(c) || (c.Left > control.Left && SameRow(c, control))))
            {
                if (moved.Add(other))
                    pending.Enqueue(other);
            }
        }
        return moved;
    }

    private static bool IsText(Control control) => control is Label or CheckBox or RadioButton
        && (control.AutoSize || (control is Label && !IsStretched(control) && control.Height < control.Font.Height * 2));

    private static int RightOf(Control control) => control.Left + (IsText(control) && control.AutoSize ? Math.Max(control.Width, control.PreferredSize.Width) : control.Width);

    private static bool SameRow(Control a, Control b) => a.Top < b.Bottom && b.Top < a.Bottom;

    private static bool OnlyRight(Control control) => control.Anchor.HasFlag(AnchorStyles.Right) && !control.Anchor.HasFlag(AnchorStyles.Left);

    private static bool IsStretched(Control control) => control.Anchor.HasFlag(AnchorStyles.Right) && control.Anchor.HasFlag(AnchorStyles.Left);

    // The margin a label has after its text can go under its field.
    private static int Tolerance(Control control) => control.LogicalToDeviceUnits(3);

    // Nothing can go under a radio button or a check box: its circle or its box is on its left edge.
    private static int ToleranceOver(Control field) => field is RadioButton or CheckBox ? 0 : Tolerance(field);

    private static int Gap(Control control) => control.LogicalToDeviceUnits(4);
}
