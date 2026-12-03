using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using Mazandasht.Core.Domain;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class DashboardLayoutTests
    {
        private static DashboardLayoutDocument CreateLayout()
        {
            return DashboardLayoutFactory.CreateDefault("SECONDARY", "ops", "PUBLIC", 1920, 1080);
        }

        [Test]
        public void DefaultOperationsLayoutHasOnlyRegisteredRealWidgetTypes()
        {
            var layout = CreateLayout();
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Empty);
            Assert.That(layout.Widgets.Count, Is.EqualTo(5));
        }

        [Test]
        public void WidgetOutsideCanvasIsRejected()
        {
            var layout = CreateLayout();
            layout.Widgets[0].X = 1800;
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Not.Empty);
        }

        [Test]
        public void OverlapIsRejectedWhenPreventOverlapIsEnabled()
        {
            var layout = CreateLayout();
            layout.Widgets[1].X = layout.Widgets[0].X + 40;
            Assert.That(DashboardLayoutValidator.FindOverlaps(layout).Count, Is.GreaterThan(0));
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Not.Empty);
        }

        [Test]
        public void OverlapCanBeAllowedExplicitly()
        {
            var layout = CreateLayout();
            layout.Widgets[1].X = layout.Widgets[0].X + 40;
            layout.PreventOverlap = false;
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Empty);
        }

        [Test]
        public void SnapToGridRoundsToNearestStep()
        {
            Assert.That(DashboardLayoutValidator.SnapToGrid(29, 20), Is.EqualTo(20));
            Assert.That(DashboardLayoutValidator.SnapToGrid(31, 20), Is.EqualTo(40));
            Assert.That(DashboardLayoutValidator.SnapToGrid(-11, 20), Is.EqualTo(-20));
        }

        [TestCase("OPERATOR", false, false)]
        [TestCase("ACCOUNTANT", false, false)]
        [TestCase("MANAGER", false, true)]
        [TestCase("ADMIN", false, true)]
        [TestCase("DEVELOPER", false, true)]
        [TestCase("OPERATOR", true, true)]
        public void LayoutManagementRequiresPrivilegedRole(string role, bool isAdministrator, bool expected)
        {
            Assert.That(DashboardLayoutValidator.CanManageLayouts(role, isAdministrator), Is.EqualTo(expected));
        }

        [TestCase("PUBLIC", "OPERATOR", false, true)]
        [TestCase("PUBLIC", "MANAGER", false, true)]
        [TestCase("MANAGEMENT", "OPERATOR", false, false)]
        [TestCase("MANAGEMENT", "MANAGER", false, true)]
        [TestCase("MANAGEMENT", "ADMIN", false, true)]
        [TestCase("MANAGEMENT", "DEVELOPER", false, true)]
        [TestCase("UNKNOWN", "MANAGER", false, false)]
        public void PrivacyProfileAccessIsRoleGated(string profile, string role, bool isAdministrator, bool expected)
        {
            Assert.That(DashboardLayoutValidator.CanAccessPrivacyProfile(profile, role, isAdministrator),
                Is.EqualTo(expected));
        }

        [Test]
        public void ResizeUsesAccumulatedPointerDeltaAcrossIncrementalDragEvents()
        {
            // Two 9-DIP drag events at 45% zoom represent 40 reference pixels in total.
            int width = DashboardLayoutValidator.CalculateResizedDimension(
                340, 18, 0.45, 20, true, 120, 1000);
            Assert.That(width, Is.EqualTo(380));
        }

        [Test]
        public void ResizeSnapsThenClampsToAvailableCanvasSpace()
        {
            int width = DashboardLayoutValidator.CalculateResizedDimension(
                340, 200, 1.0, 20, true, 120, 420);
            Assert.That(width, Is.EqualTo(420));
        }

        [Test]
        public void ResizeRejectsInvalidZoomAndBounds()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DashboardLayoutValidator.CalculateResizedDimension(340, 20, 0, 20, true, 120, 1000));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                DashboardLayoutValidator.CalculateResizedDimension(340, 20, 1, 20, true, 120, 100));
        }

        [Test]
        public void SchemaOneLayoutsUpgradeWithVisibleUnlockedLayers()
        {
            var layout = CreateLayout();
            layout.SchemaVersion = 1;
            layout.Widgets[0].IsVisible = false;
            layout.Widgets[0].IsLocked = true;
            layout.Widgets[0].GroupId = "legacy";
            DashboardLayoutValidator.UpgradeSchema(layout);
            Assert.That(layout.SchemaVersion, Is.EqualTo(2));
            Assert.That(layout.Widgets[0].IsVisible, Is.True);
            Assert.That(layout.Widgets[0].IsLocked, Is.False);
            Assert.That(layout.Widgets[0].GroupId, Is.Null);
        }

        [Test]
        public void AdvancedWidgetTypesRespectPageAndPrivacyRegistry()
        {
            var layout = CreateLayout();
            layout.Widgets.Clear();
            layout.Widgets.Add(new DashboardWidgetPlacement {
                Id = "donut", Type = DashboardWidgetTypes.DocumentStatusDonut,
                X = 40, Y = 40, Width = 500, Height = 300, ZIndex = 8
            });
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Empty);
            layout.Widgets.Add(new DashboardWidgetPlacement {
                Id = "private-table", Type = DashboardWidgetTypes.RecentWeighTicketsTable,
                X = 560, Y = 40, Width = 900, Height = 300, ZIndex = 9
            });
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Not.Empty);
            layout.PrivacyProfile = "MANAGEMENT";
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Empty);
        }

        [TestCase(1920, 1080)]
        [TestCase(2560, 1440)]
        [TestCase(3840, 2160)]
        public void OperationalAndTvWallTemplatesFitSupportedResolutions(int width, int height)
        {
            var current = DashboardLayoutFactory.CreateDefault("SECONDARY", "ops", "PUBLIC", width, height);
            var operational = DashboardLayoutTemplateFactory.Create("ops.operational", current);
            var tvWall = DashboardLayoutTemplateFactory.Create("ops.tvwall", current);
            Assert.That(DashboardLayoutValidator.Validate(operational), Is.Empty);
            Assert.That(DashboardLayoutValidator.Validate(tvWall), Is.Empty);
            Assert.That(operational.Widgets.Any(w => w.Type == DashboardWidgetTypes.WeighTrendColumnSevenDays), Is.True);
            Assert.That(tvWall.Widgets.Any(w => w.Type == DashboardWidgetTypes.WeighTrendLineSevenDays), Is.True);
        }

        [Test]
        public void ManagementTemplateRequiresManagementProfileAndContainsAnalyticalWidgets()
        {
            var publicLayout = DashboardLayoutFactory.CreateDefault("SECONDARY", "ops", "PUBLIC", 1920, 1080);
            Assert.Throws<UnauthorizedAccessException>(() =>
                DashboardLayoutTemplateFactory.Create("ops.management", publicLayout));
            publicLayout.PrivacyProfile = "MANAGEMENT";
            var management = DashboardLayoutTemplateFactory.Create("ops.management", publicLayout);
            Assert.That(DashboardLayoutValidator.Validate(management), Is.Empty);
            Assert.That(management.Widgets.Any(w => w.Type == DashboardWidgetTypes.DocumentStatusDonut), Is.True);
            Assert.That(management.Widgets.Any(w => w.Type == DashboardWidgetTypes.RecentWeighTicketsTable), Is.True);
        }

        [Test]
        public void LayerMetadataSurvivesJsonRoundTrip()
        {
            var layout = CreateLayout();
            layout.Widgets[0].GroupId = "group-a";
            layout.Widgets[0].IsLocked = true;
            layout.Widgets[1].IsVisible = false;
            var serializer = new JavaScriptSerializer();
            var restored = DashboardLayoutValidator.UpgradeSchema(
                serializer.Deserialize<DashboardLayoutDocument>(serializer.Serialize(layout)));
            Assert.That(restored.Widgets[0].GroupId, Is.EqualTo("group-a"));
            Assert.That(restored.Widgets[0].IsLocked, Is.True);
            Assert.That(restored.Widgets[1].IsVisible, Is.False);
        }

        [Test]
        public void ClampKeepsWidgetInsideCanvas()
        {
            Assert.That(DashboardLayoutValidator.ClampCoordinate(1900, 1920, 420), Is.EqualTo(1500));
            Assert.That(DashboardLayoutValidator.ClampCoordinate(-20, 1920, 420), Is.EqualTo(0));
        }

        [Test]
        public void DuplicateWidgetIdentifiersAreRejected()
        {
            var layout = CreateLayout();
            layout.Widgets[1].Id = layout.Widgets[0].Id;
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Not.Empty);
        }

        [Test]
        public void OldSchemaZeroIsUpgradedAndFutureSchemaIsRejected()
        {
            var layout = CreateLayout();
            layout.SchemaVersion = 0;
            Assert.That(DashboardLayoutValidator.UpgradeSchema(layout).SchemaVersion,
                Is.EqualTo(DashboardLayoutValidator.CurrentSchemaVersion));
            layout.SchemaVersion = DashboardLayoutValidator.CurrentSchemaVersion + 1;
            Assert.Throws<InvalidOperationException>(() => DashboardLayoutValidator.UpgradeSchema(layout));
        }

        [Test]
        public void LayoutJsonRoundTripsWithoutLosingPixelGeometry()
        {
            var layout = CreateLayout();
            var serializer = new JavaScriptSerializer();
            string json = serializer.Serialize(layout);
            var restored = serializer.Deserialize<DashboardLayoutDocument>(json);
            Assert.That(restored.WidthPx, Is.EqualTo(1920));
            Assert.That(restored.Widgets.Count, Is.EqualTo(5));
            Assert.That(restored.Widgets[4].X, Is.EqualTo(40));
            Assert.That(restored.Widgets[4].Width, Is.EqualTo(1840));
        }

        [Test]
        public void WidgetTypeMustBelongToSelectedPage()
        {
            var layout = CreateLayout();
            layout.PageId = "finance";
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Not.Empty);
        }

        [Test]
        public void DefaultLayoutFits1366By768Display()
        {
            var layout = DashboardLayoutFactory.CreateDefault("SECONDARY", "ops", "PUBLIC", 1366, 768);
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Empty);
            Assert.That(layout.Widgets.All(w => w.X + w.Width <= 1366 && w.Y + w.Height <= 768), Is.True);
        }

        [Test]
        public void MarketLayoutContainsOnlyRealMarketWidget()
        {
            var layout = DashboardLayoutFactory.CreateDefault("PRIMARY", "market", "PUBLIC", 1920, 1080);
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Empty);
            Assert.That(layout.Widgets.Count, Is.EqualTo(1));
            Assert.That(layout.Widgets[0].Type, Is.EqualTo(DashboardWidgetTypes.MarketQuotes));
        }

        [Test]
        public void UnknownWidgetTypeIsRejected()
        {
            var layout = CreateLayout();
            layout.Widgets[0].Type = "custom.arbitrary";
            Assert.That(DashboardLayoutValidator.Validate(layout), Is.Not.Empty);
        }
    }
}
