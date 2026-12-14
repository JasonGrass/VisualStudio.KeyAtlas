using System;
using System.ComponentModel.Design;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using Task = System.Threading.Tasks.Task;

[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]

namespace KeyAtlas;

/// <summary>按需加载工作台，在当前 Visual Studio 实例内读取和编辑快捷键。</summary>
[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[ProvideMenuResource("Menus.ctmenu", 3)]
[Guid("5ecc45b6-628a-4dde-b6bc-55c444a77340")]
public sealed class ShortcutPackage : AsyncPackage
{
    protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
    {
        var menus = (IMenuCommandService)await GetServiceAsync(typeof(IMenuCommandService));
        var dte = (DTE)await GetServiceAsync(typeof(DTE));
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
        var command = new CommandID(new Guid("c84c3616-4377-4a04-9824-dc20d28588ad"), 0x0100);
        menus.AddCommand(new MenuCommand((sender, args) => Open(dte), command));
    }

    private static void Open(DTE dte)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        var store = new DteBindings(dte);
        var window = new ShortcutWindow(store);
        new WindowInteropHelper(window).Owner = dte.MainWindow.HWnd;
        window.ShowDialog();
        // 等待工作台退出模态循环，避免原生选项页被遮挡或无法输入。
        if (window.OpenKeyboardRequested) store.ShowKeyboard();
    }
}
