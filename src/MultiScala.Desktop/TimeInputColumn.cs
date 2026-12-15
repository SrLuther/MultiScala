namespace MultiScala.Desktop;

internal sealed class DataGridViewTimeColumn : DataGridViewColumn
{
    internal DataGridViewTimeColumn() : base(new DataGridViewTimeCell()) { }
}

internal sealed class DataGridViewTimeCell : DataGridViewTextBoxCell
{
    public override Type EditType => typeof(DataGridViewTimeEditingControl);
    public override Type ValueType => typeof(string);
    public override object DefaultNewRowValue => string.Empty;

    public override void InitializeEditingControl(int rowIndex, object? initialFormattedValue, DataGridViewCellStyle dataGridViewCellStyle)
    {
        base.InitializeEditingControl(rowIndex, initialFormattedValue, dataGridViewCellStyle);
        if (DataGridView?.EditingControl is DataGridViewTimeEditingControl ctl)
        {
            ctl.Text = initialFormattedValue?.ToString() ?? string.Empty;
            ((IDataGridViewEditingControl)ctl).EditingControlValueChanged = false;
        }
    }
}

internal sealed class DataGridViewTimeEditingControl : MaskedTextBox, IDataGridViewEditingControl
{
    private DataGridView? _grid;
    private bool _valueChanged;
    private int _rowIndex;

    public DataGridViewTimeEditingControl()
    {
        Mask = "00:00";
        InsertKeyMode = InsertKeyMode.Overwrite;
        TextMaskFormat = MaskFormat.IncludeLiterals;
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        _valueChanged = true;
        _grid?.NotifyCurrentCellDirty(true);
    }

    void IDataGridViewEditingControl.ApplyCellStyleToEditingControl(DataGridViewCellStyle style)
    {
        if (style.Font is not null) Font = style.Font;
        ForeColor = style.ForeColor;
        BackColor = style.BackColor;
    }

#pragma warning disable CS8769
    DataGridView IDataGridViewEditingControl.EditingControlDataGridView { get => _grid!; set => _grid = value!; }

    object IDataGridViewEditingControl.EditingControlFormattedValue
    {
        get => MaskFull ? Text : string.Empty;
        set => Text = value?.ToString() ?? string.Empty;
    }
#pragma warning restore CS8769

    int IDataGridViewEditingControl.EditingControlRowIndex { get => _rowIndex; set => _rowIndex = value; }
    bool IDataGridViewEditingControl.EditingControlValueChanged { get => _valueChanged; set => _valueChanged = value; }
    Cursor IDataGridViewEditingControl.EditingPanelCursor => Cursors.IBeam;
    bool IDataGridViewEditingControl.RepositionEditingControlOnValueChange => false;

    bool IDataGridViewEditingControl.EditingControlWantsInputKey(Keys keyData, bool dataGridViewWantsInputKey)
    {
        var key = keyData & Keys.KeyCode;
        if (key is Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.Delete or Keys.Back)
            return true;
        return !dataGridViewWantsInputKey;
    }

    object IDataGridViewEditingControl.GetEditingControlFormattedValue(DataGridViewDataErrorContexts context)
        => ((IDataGridViewEditingControl)this).EditingControlFormattedValue;

    void IDataGridViewEditingControl.PrepareEditingControlForEdit(bool selectAll)
    {
        if (selectAll) SelectAll();
    }
}

