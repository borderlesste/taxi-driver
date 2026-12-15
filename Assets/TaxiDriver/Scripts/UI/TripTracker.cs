using UnityEngine;
using UnityEngine.UIElements;
using static TaxiDriver.UIKit;

namespace TaxiDriver
{
    // Seguimiento visual local. No toca ni el movimiento del vecino ni el volante.
    sealed class TripTracker
    {
        readonly Transform player;
        readonly Label caption;
        readonly VisualElement button, options, marker, door, overlay, dot;
        TrafficCar car;
        Pedestrian walker;
        Address address;
        string title, status;
        int distance = -1;
        bool arrived;
        Transform Actor => car != null ? car.transform : walker != null ? walker.transform : null;
        public string Title => Actor == null ? null : title;
        public string Status => status;

        public TripTracker(VisualElement root, VisualElement map, VisualElement controls, VisualElement limit, Transform player)
        {
            this.player = player;
            overlay = Box().Absolute(0, 0, 0, 0);
            root.Insert(0, overlay);
            overlay.RegisterCallback<ClickEvent>(e => SelectAt(e.position));
            dot = Marker(Theme.Info, 10);
            overlay.Add(dot);
            marker = Marker(Theme.Info, 9);
            door = Marker(Theme.Good, 8);
            map.Add(door);
            map.Add(marker);
            caption = Text(Loc.T("hud.follow"), 12, Theme.Info, Weight.Bold);
            button = Box(Theme.HudBg).Size(76, 42).Center().Radius(12).Kids(caption);
            options = Column(3).Radius(12).Bg(Theme.HudBg);
            options.Kids(Option("hud.car", false), Option("hud.walker", true));
            button.OnClick(() => {
                if (Actor != null) Select(null, null);
                else { button.Show(false); options.Show(true); }
            });
            options.Show(false);
            controls.Kids(map, HRow(8).Kids(Column().Kids(button, options), limit));
        }

        VisualElement Option(string key, bool pedestrian) =>
            Box().Size(76, 34).Center().Kids(Text(Loc.T(key), 12, Theme.Text, Weight.Bold)).OnClick(() => {
                var cam = App.Instance.Camera.cam;
                float best = float.PositiveInfinity;
                TrafficCar candidate = null;
                Pedestrian neighbor = null;
                void Consider(Transform t, TrafficCar c, Pedestrian p)
                {
                    var v = cam.WorldToViewportPoint(t.position + Vector3.up);
                    float score = (t.position - player.position).sqrMagnitude;
                    if (v.z < 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) score += 6400f;
                    if (score < best) { best = score; candidate = c; neighbor = p; }
                }
                if (pedestrian) foreach (var p in Pedestrian.All) Consider(p.transform, null, p);
                else foreach (var c in TrafficCar.All) Consider(c.transform, c, null);
                Select(candidate, neighbor);
            });

        static VisualElement Marker(Color color, float size)
        {
            var mark = Box(color).Size(size, size).Border(1.5f, Color.white).Radius(size / 2f).Absolute(0, 0).Show(false);
            mark.pickingMode = PickingMode.Ignore;
            return mark;
        }

        void SelectAt(Vector3 panel)
        {
            var cam = App.Instance.Camera.cam;
            float scale = Screen.height / 390f;
            var ray = cam.ScreenPointToRay(new Vector3(panel.x * scale, Screen.height - panel.y * scale, 0f));
            if (Physics.Raycast(ray, out var hit, 150f))
            {
                var c = hit.collider.GetComponentInParent<TrafficCar>();
                var p = hit.collider.GetComponentInParent<Pedestrian>();
                if (c != null || p != null) { Select(c, p); return; }
            }
            options.Show(false);
            button.Show(true);
        }

        void Select(TrafficCar c, Pedestrian p)
        {
            car = c; walker = p;
            address = null;
            distance = -1;
            options.Show(false);
            button.Show(true);
            caption.text = Loc.T(Actor == null ? "hud.follow" : "hud.unfollow");
            marker.Show(Actor != null);
            door.Show(false);
            dot.Show(false);
            Update();
        }

        public void Update()
        {
            var t = Actor;
            if (!t) return;
            var target = car != null ? car.Destination : walker.Destination;
            bool here = car != null ? car.parked : walker.AtDoor;
            int meters = Mathf.RoundToInt(Vector3.Distance(t.position, player.position));
            if (address != target || arrived != here || distance != meters)
            {
                arrived = here;
                distance = meters;
                if (address != target)
                {
                    address = target;
                    string who = car != null ? Loc.T("hud.car") + " " + (TrafficCar.All.IndexOf(car) + 1)
                        : Loc.T("hud.walker") + " " + (Pedestrian.All.IndexOf(walker) + 1);
                    title = who + " · " + Loc.T("place." + target.kind);
                }
                status = here ? Loc.T(car != null ? "hud.parked" : "hud.arrived") : Loc.T("hud.away", meters);
            }

            var offset = t.position - player.position;
            float ratio = Mathf.Max(1f, Mathf.Max(Mathf.Abs(offset.x) / 56f, Mathf.Abs(offset.z) / 39f));
            marker.style.left = 60f + offset.x / ratio;
            marker.style.top = 43f - offset.z / ratio;
            marker.Bg(here ? Theme.Good : Theme.Info);
            var end = (car != null ? target.bay : target.Door) - player.position;
            door.Show(!here && Mathf.Abs(end.x) < 59f && Mathf.Abs(end.z) < 42f);
            door.style.left = 61f + end.x;
            door.style.top = 44f - end.z;

            var cam = App.Instance.Camera.cam;
            var point = t.position + Vector3.up * 2.35f;
            var screen = cam.WorldToScreenPoint(point);
            bool visible = screen.z > 0f && meters < 125 &&
                !CityVisibility.Hidden(cam.transform.position, point, Vector3.one * 0.05f);
            dot.Show(visible);
            if (!visible) return;
            float scale = 390f / Screen.height;
            dot.style.left = screen.x * scale - overlay.worldBound.x - 5f;
            dot.style.top = (Screen.height - screen.y) * scale - overlay.worldBound.y - 5f;
        }
    }
}
