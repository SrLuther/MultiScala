using System.Drawing;

namespace MultiScala.Desktop;

internal sealed partial class MainForm
{
    private void BuildValidationCatalogTab(TabPage page)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Canvas,
            Padding = new Padding(4)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 52));

        var searchPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, BackColor = Canvas, Padding = new Padding(0, 0, 0, 8) };
        searchPanel.Controls.Add(new Label { Text = "Pesquisar códigos, nomes ou descrições", AutoSize = true, ForeColor = Navy, Margin = new Padding(0, 8, 10, 0) });
        var search = new TextBox { Width = 360, Margin = new Padding(0, 3, 0, 0), AccessibleName = "Pesquisar códigos de validação" };
        searchPanel.Controls.Add(search);

        var entries = ValidationCodeCatalog.All.ToList();
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            RowHeadersVisible = false
        };
        grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ValidationCodeEntry.Code), HeaderText = "Código", FillWeight = 12 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ValidationCodeEntry.Classification), HeaderText = "Tipo", FillWeight = 12 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ValidationCodeEntry.Name), HeaderText = "Validação", FillWeight = 27 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ValidationCodeEntry.Description), HeaderText = "Descrição", FillWeight = 49 });

        var details = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 10f),
            WordWrap = true,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            AccessibleName = "Detalhes do código de validação"
        };

        void RefreshRows()
        {
            var query = search.Text.Trim();
            var filtered = entries.Where(entry => query.Length == 0
                || entry.Code.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || entry.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || entry.Description.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || entry.Rule.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || entry.Causes.Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
            grid.DataSource = filtered;
            if (filtered.Count > 0)
            {
                if (grid.Rows.Count > 0) grid.Rows[0].Selected = true;
                ShowDetails(filtered[0]);
            }
            else details.Text = "Nenhum código corresponde à pesquisa.";
        }

        grid.DataBindingComplete += (_, _) =>
        {
            if (grid.Rows.Count > 0 && grid.CurrentRow is null)
                grid.Rows[0].Selected = true;
        };

        void ShowDetails(ValidationCodeEntry entry)
        {
            details.Text = $"{entry.Code} — {entry.Name}\nClassificação: {entry.Classification}\n\nDescrição\n{entry.Description}\n\nRegra\n{entry.Rule}\n\nPossíveis causas\n{entry.Causes}\n\nImpacto operacional\n{entry.Impact}\n\nSugestões de correção\n{entry.Suggestions}";
        }

        search.TextChanged += (_, _) => RefreshRows();
        grid.SelectionChanged += (_, _) =>
        {
            if (grid.CurrentRow?.DataBoundItem is ValidationCodeEntry entry) ShowDetails(entry);
        };
        layout.Controls.Add(searchPanel, 0, 0);
        layout.Controls.Add(grid, 0, 1);
        layout.Controls.Add(details, 0, 2);
        page.Controls.Add(layout);
        RefreshRows();
    }
}
