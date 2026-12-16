namespace UniSandbox.Tests
{
    internal sealed class UnityAssetNamesTests
    {
        [TestCase(".git")]
        [TestCase(".gitignore")]
        [TestCase("Samples~")]
        [TestCase("cvs")]
        [TestCase("CVS")]
        [TestCase("Notes.tmp")]
        public void IsIgnoredFile_IsTrueForANameTheEditorIgnores(string name)
        {
            Assert.That(UnityAssetNames.IsIgnoredFile(name), Is.True);
        }

        [TestCase("package.json")]
        [TestCase("A.cs.meta")]
        [TestCase("tmp")]
        [TestCase("a~b")]
        [TestCase("a.b")]
        public void IsIgnoredFile_IsFalseForOtherNames(string name)
        {
            Assert.That(UnityAssetNames.IsIgnoredFile(name), Is.False);
        }

        [TestCase(".sandboxes", true)]
        [TestCase("Sandboxes~", true)]
        [TestCase("CVS", true)]
        [TestCase("Sandboxes", false)]
        [TestCase("Folder.tmp", false)]
        public void IsIgnoredFolder_IgnoresTmpOnlyForFiles(string name, bool expected)
        {
            Assert.That(UnityAssetNames.IsIgnoredFolder(name), Is.EqualTo(expected));
        }
    }
}
