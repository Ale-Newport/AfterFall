using Afterfall.Domain.World;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>An elevator's floor buttons: every floor of the building, counted from 1 at the street, the current one marked.</summary>
    public sealed class LiftWindow : WindowBase
    {
        public LiftWindow(UiManager ui, GameController gc, CityBuildingViews views, string buildingId, PlacedPlan building, int current)
            : base(ui, gc, "Elevator", "window--menu")
        {
            // The name of the house stands where it can go on in a second line: many are longer than the head of so narrow a window.
            Root.Add(UiKit.Text($"{building.Plan.Name}, {building.Plan.Floors} floors. You are on floor {AddressWords.Floor(current)}.", "muted"));
            var floors = Root.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            var grid = floors.Put(UiKit.Div("row", "wrap-row"));
            for (int f = building.Plan.Floors - 1; f >= 0; f--)
            {
                int floor = f;
                string label = AddressWords.Floor(f);
                PlanRoom room = building.Plan.Rooms.Find(r => r.Floor == f && !r.Name.Contains("stair hall") && !r.Name.Contains("Entrance hall"));
                Button b = grid.Put(UiKit.Btn(label, () =>
                {
                    Ui.CloseWindow();
                    views.TakeLift(buildingId, floor);
                }, "lift-floor"));
                if (room != null) b.tooltip = AddressWords.Shown(room.Name);
                if (f == current) b.AddToClassList("btn--selected");
            }
        }

        public override void Refresh() { }
    }
}
