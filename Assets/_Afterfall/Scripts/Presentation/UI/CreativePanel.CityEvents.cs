using Afterfall.Domain.Outbreak;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // Making something happen in the city.
    public sealed partial class CreativePanel
    {
        private void CityEventRow(VisualElement column)
        {
            if (!OutbreakTimeline.Supports(_gc.Session.World)) return;
            Label head = column.Put(UiKit.Text("Something happens nearby", "muted"));
            VisualElement row = column.Put(UiKit.Div("row"));
            row.style.flexWrap = Wrap.Wrap;
            foreach ((CityEventKind kind, string name) in new[]
            {
                (CityEventKind.Helicopter, "Helicopter"), (CityEventKind.Sirens, "Sirens"), (CityEventKind.Gunfire, "Shots"), (CityEventKind.Bell, "Church bell"),
                (CityEventKind.Transformer, "Transformer"), (CityEventKind.Fire, "House fire"), (CityEventKind.Scream, "Scream")
            })
            {
                CityEventKind k = kind;
                row.Add(UiKit.Btn(name, () => Report(_gc.Session.Creative.MakeCityEvent(k)), "btn--small"));
            }
            void Show()
            {
                bool there = _gc.Session.Outbreak != null;
                UiKit.Show(head, there);
                UiKit.Show(row, there);
            }
            Show();
            column.schedule.Execute(Show).Every(500);
        }
    }
}
