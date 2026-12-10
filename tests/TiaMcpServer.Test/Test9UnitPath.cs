using TiaMcpServer.Siemens;

namespace TiaMcpServer.Test
{
    /// <summary>
    /// Tests for the 'Software units/&lt;unit&gt;/...' path convention that addresses the blocks,
    /// types and tag tables inside a PLC software unit. These tests do not connect to TIA Portal.
    /// </summary>
    [TestClass]
    public class Test9UnitPath
    {
        [TestMethod]
        [DataRow("Software units/Unit1/Group/Block", "Unit1", "Group/Block")]
        [DataRow("Software units/Unit1/Block", "Unit1", "Block")]
        [DataRow("Software units/Unit1", "Unit1", "")]
        [DataRow("software UNITS/Unit1/Group", "Unit1", "Group")]
        [DataRow("Software units\\Unit1\\Group", "Unit1", "Group")]
        [DataRow("/Software units/Unit1/Group/", "Unit1", "Group")]
        [DataRow("./Software units//Unit1/A/B/C", "Unit1", "A/B/C")]
        public void TrySplitUnitPath_UnitPath_ReturnsUnitAndRest(string path, string expectedUnit, string expectedRest)
        {
            // Arrange / Act
            var isUnitPath = Portal.TrySplitUnitPath(path, out var unit, out var rest);

            // Assert
            Assert.IsTrue(isUnitPath);
            Assert.AreEqual(expectedUnit, unit);
            Assert.AreEqual(expectedRest, rest);
        }

        [TestMethod]
        [DataRow("")]
        [DataRow(null)]
        [DataRow("Group/Block")]
        [DataRow("Block")]
        [DataRow("1_Tests/Software units/Unit1")]
        [DataRow("Software units2/Unit1")]
        public void TrySplitUnitPath_PlcSoftwarePath_IsNotAUnitPath(string? path)
        {
            // Arrange / Act
            var isUnitPath = Portal.TrySplitUnitPath(path, out var unit, out var rest);

            // Assert
            Assert.IsFalse(isUnitPath);
            Assert.AreEqual(string.Empty, unit);
            Assert.AreEqual(string.Empty, rest);
        }

        [TestMethod]
        [DataRow("Software units")]
        [DataRow("Software units/")]
        public void TrySplitUnitPath_FolderWithoutUnitName_NamesNoUnit(string path)
        {
            // Arrange / Act
            var isUnitPath = Portal.TrySplitUnitPath(path, out var unit, out var rest);

            // Assert
            Assert.IsTrue(isUnitPath);
            Assert.AreEqual(string.Empty, unit);
            Assert.AreEqual(string.Empty, rest);
        }

        [TestMethod]
        public void TrySplitUnitPath_ParentSegments_AreKeptSoTheyNeverMatchAUnitName()
        {
            // Arrange / Act
            var isUnitPath = Portal.TrySplitUnitPath("Software units/../Group", out var unit, out var rest);

            // Assert: '..' stays a plain segment; a unit lookup by this name finds nothing
            Assert.IsTrue(isUnitPath);
            Assert.AreEqual("..", unit);
            Assert.AreEqual("Group", rest);
        }

        [TestMethod]
        public void UnitPathPrefix_UnitName_IsTheFolderAndTheName()
        {
            // Arrange / Act
            var prefix = Portal.UnitPathPrefix("Unit1");

            // Assert
            Assert.AreEqual("Software units/Unit1", prefix);
            Assert.IsTrue(Portal.TrySplitUnitPath(prefix + "/Group", out var unit, out var rest));
            Assert.AreEqual("Unit1", unit);
            Assert.AreEqual("Group", rest);
        }
    }
}
