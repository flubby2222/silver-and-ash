using System.Security.AccessControl;
using System.Security.Principal;
using SilverAndAsh.Core.Photos;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>
/// A folder nothing can be written into is refused before a window opens (issue #231): the start asks
/// <see cref="PhotoFolder.EnsureWritable"/> and says why.
/// </summary>
public sealed class PhotoFolderWritableTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"photo-writable-{Guid.NewGuid():N}");

    public PhotoFolderWritableTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_new_folder_is_made_and_an_existing_one_is_left_as_it_was()
    {
        var folder = Path.Combine(_root, "new", "deeper");
        PhotoFolder.EnsureWritable(folder);
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder));

        var kept = Path.Combine(folder, "ghoul-4m.png");
        File.WriteAllBytes(kept, [1, 2, 3]);
        PhotoFolder.EnsureWritable(folder);

        Assert.Equal([kept], Directory.EnumerateFileSystemEntries(folder));
    }

    [Theory]
    [InlineData("")]
    [InlineData("pictures")]
    public void A_file_in_the_way_is_refused_with_the_folder_and_the_reason(string below)
    {
        var file = Path.Combine(_root, "taken.txt");
        File.WriteAllText(file, "x");
        var folder = below.Length == 0 ? file : Path.Combine(file, below);

        var error = Assert.Throws<PhotoFolderNotWritableException>(() => PhotoFolder.EnsureWritable(folder));

        var line = StartFailure.Describe(error);
        Assert.StartsWith($"Cannot write into the folder '{folder}': ", line, StringComparison.Ordinal);
        Assert.NotNull(error.InnerException);
        Assert.Contains(error.InnerException.Message, line, StringComparison.Ordinal);
    }

    [Fact]
    public void A_folder_that_is_there_but_takes_no_new_file_is_refused()
    {
        var folder = Path.Combine(_root, "closed");
        Directory.CreateDirectory(folder);
        AllowNewFiles(folder, false);
        try
        {
            Assert.Throws<PhotoFolderNotWritableException>(() => PhotoFolder.EnsureWritable(folder));
        }
        finally
        {
            AllowNewFiles(folder, true);
        }
    }

    // Takes away (or gives back) the right to make files in a folder, the way each system does it.
    private static void AllowNewFiles(string folder, bool allowed)
    {
        if (OperatingSystem.IsWindows())
        {
            var info = new DirectoryInfo(folder);
            var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.CreateFiles, AccessControlType.Deny);
            var security = info.GetAccessControl();
            if (allowed)
            {
                security.RemoveAccessRule(rule);
            }
            else
            {
                security.AddAccessRule(rule);
            }

            info.SetAccessControl(security);
        }
        else
        {
            const UnixFileMode readOnly = UnixFileMode.UserRead | UnixFileMode.UserExecute;
            File.SetUnixFileMode(folder, allowed ? readOnly | UnixFileMode.UserWrite : readOnly);
        }
    }
}
