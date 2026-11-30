// SPDX-License-Identifier: GPL-2.0-or-later
// Shinji. Copyright (C) 2026 The Shinji developers.
using System.Windows.Controls;

namespace Shinji.Ui.Pages;

/// <summary>Production (spec §31); DataContext: <see cref="ProductionViewModel"/>.</summary>
public partial class ProductionPage : UserControl
{
    public ProductionPage() => InitializeComponent();
}

/// <summary>Quality Checker (spec §32); DataContext: <see cref="QualityCheckerViewModel"/>.</summary>
public partial class QualityCheckerPage : UserControl
{
    public QualityCheckerPage() => InitializeComponent();
}
