using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace StarTrailStudio.App.Services;
// Native Common Item Dialog: WPF's wrapper does not expose OnSelectionChange.
public static class ImageSelectionDialog
{
    public static string[] SelectImages()
    {
        var dialog = (IFileOpenDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7"), throwOnError: true)!)!;
        uint cookie = 0;
        bool advised = false;
        try
        {
            dialog.GetOptions(out uint options);
            dialog.SetOptions(options | 0x200 | 0x40 | 0x1000 | 0x800); // multi-select, filesystem, existing files/path
            Filter[] filters = GetFilters();
            dialog.SetFileTypes((uint)filters.Length, filters);
            var events = new SelectionEvents(dialog);
            events.UpdateTitle(0);
            dialog.Advise(events, out cookie);
            advised = true;
            IntPtr owner = Application.Current?.MainWindow is Window window ? new WindowInteropHelper(window).Handle : IntPtr.Zero;
            int result = dialog.Show(owner);
            if (result == unchecked((int)0x800704C7))
            {
                return []; // User canceled.
            }

            Marshal.ThrowExceptionForHR(result);
            dialog.GetResults(out var items);
            try
            {
                return ReadImages(items);
            }
            finally
            {
                Marshal.ReleaseComObject(items);
            }
        }
        finally
        {
            try
            {
                if (advised)
                {
                    dialog.Unadvise(cookie);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(dialog);
            }
        }
    }

    internal static Filter[] GetFilters() =>
    [
        new(Application.Current?.TryFindResource("ImageFilterAll") as string ?? "Images", "*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.nef;*.raf;*.arw;*.srf;*.sr2;*.crw;*.cr2;*.cr3"),
        new("Nikon RAW (NEF)", "*.nef"),
        new("Fujifilm RAW (RAF)", "*.raf"),
        new(Application.Current?.TryFindResource("ImageFilterSonyRaw") as string ?? "Sony RAW (ARW, SRF, SR2)", "*.arw;*.srf;*.sr2"),
        new(Application.Current?.TryFindResource("ImageFilterCanonRaw") as string ?? "Canon RAW (CRW, CR2, CR3)", "*.crw;*.cr2;*.cr3"),
        new("JPEG", "*.jpg;*.jpeg"), new("PNG", "*.png"), new("TIFF", "*.tif;*.tiff")
    ];

    internal static bool IsImage(string path) => RawImageCodec.Supports(path) || Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".tif" or ".tiff";

    private static string[] ReadImages(IShellItemArray items)
    {
        items.GetCount(out uint count);
        var paths = new List<string>();
        for (uint i = 0; i < count; i++)
        {
            items.GetItemAt(i, out var item);
            try
            {
                item.GetAttributes(0x20000000, out uint attributes);
                if ((attributes & 0x20000000) != 0)
                {
                    continue; // Do not count selected folders.
                }

                item.GetDisplayName(0x80058000, out IntPtr name); // SIGDN_FILESYSPATH
                string? path;
                try
                {
                    path = Marshal.PtrToStringUni(name);
                }
                finally
                {
                    Marshal.FreeCoTaskMem(name);
                }

                if (path is not null && IsImage(path))
                {
                    paths.Add(path);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(item);
            }
        }

        return paths.ToArray();
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class SelectionEvents(IFileOpenDialog fileDialog) : IFileDialogEvents
    {
        public void UpdateTitle(int count) => fileDialog.SetTitle(string.Format(Application.Current?.TryFindResource("ImageSelectionCount") as string ?? "Select images — {0:N0} selected", count));
        public int OnSelectionChange(IntPtr dialog)
        {
            try
            {
                fileDialog.GetSelectedItems(out var items);
                try
                {
                    UpdateTitle(ReadImages(items).Length);
                }
                finally
                {
                    Marshal.ReleaseComObject(items);
                }
            }
            catch (COMException)
            {
                UpdateTitle(0);
            } // Selection can be temporarily unavailable while navigating.

            return 0;
        }

        public int OnFileOk(IntPtr dialog) => 0;
        public int OnFolderChanging(IntPtr dialog, IntPtr folder) => 0;
        public int OnFolderChange(IntPtr dialog) => OnSelectionChange(dialog);
        public int OnShareViolation(IntPtr dialog, IntPtr item, out uint response)
        {
            response = 0;
            return 0;
        }

        public int OnTypeChange(IntPtr dialog) => OnSelectionChange(dialog);
        public int OnOverwrite(IntPtr dialog, IntPtr item, out uint response) => OnShareViolation(dialog, item, out response);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct Filter(string name, string pattern)
    {
        [MarshalAs(UnmanagedType.LPWStr)]
        public string Name = name;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string Pattern = pattern;
    }

    // COM method order includes all inherited IModalWindow/IFileDialog slots.
    [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IFileOpenDialog
    {
        [PreserveSig]
        int Show(IntPtr owner);
        void SetFileTypes(uint count, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] Filter[] filters);
        void SetFileTypeIndex(uint index);
        void GetFileTypeIndex(out uint index);
        void Advise(IFileDialogEvents events, out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(uint options);
        void GetOptions(out uint options);
        void SetDefaultFolder(IShellItem folder);
        void SetFolder(IShellItem folder);
        void GetFolder(out IShellItem folder);
        void GetCurrentSelection(out IShellItem item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetResult(out IShellItem item);
        void AddPlace(IShellItem item, uint location);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);
        void Close(int result);
        void SetClientGuid(ref Guid guid);
        void ClearClientData();
        void SetFilter(IntPtr filter);
        void GetResults(out IShellItemArray items);
        void GetSelectedItems(out IShellItemArray items);
    }

    [ComVisible(true), Guid("973510DB-7D7F-452B-8975-74A85828D354"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IFileDialogEvents
    {
        [PreserveSig]
        int OnFileOk(IntPtr dialog);
        [PreserveSig]
        int OnFolderChanging(IntPtr dialog, IntPtr folder);
        [PreserveSig]
        int OnFolderChange(IntPtr dialog);
        [PreserveSig]
        int OnSelectionChange(IntPtr dialog);
        [PreserveSig]
        int OnShareViolation(IntPtr dialog, IntPtr item, out uint response);
        [PreserveSig]
        int OnTypeChange(IntPtr dialog);
        [PreserveSig]
        int OnOverwrite(IntPtr dialog, IntPtr item, out uint response);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItem
    {
        void BindToHandler(IntPtr context, ref Guid handler, ref Guid iid, out IntPtr result);
        void GetParent(out IShellItem parent);
        void GetDisplayName(uint kind, out IntPtr name);
        void GetAttributes(uint mask, out uint attributes);
        void Compare(IShellItem other, uint hint, out int order);
    }

    [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItemArray
    {
        void BindToHandler(IntPtr context, ref Guid handler, ref Guid iid, out IntPtr result);
        void GetPropertyStore(uint flags, ref Guid iid, out IntPtr store);
        void GetPropertyDescriptionList(IntPtr key, ref Guid iid, out IntPtr list);
        void GetAttributes(uint flags, uint mask, out uint attributes);
        void GetCount(out uint count);
        void GetItemAt(uint index, out IShellItem item);
        void EnumItems(out IntPtr enumerator);
    }
}
