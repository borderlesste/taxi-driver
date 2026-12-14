using UnityEngine;
using UnityEngine.UIElements;
using static TaxiDriver.UIKit;

namespace TaxiDriver
{
    public class GarageScreen : UIScreen
    {
        public override bool Landscape => true;
        VisualElement selector;
        int pointer = -1;

        public override VisualElement Build()
        {
            AdsService.HideBanner();
            App.SetPortrait(false);
            App.Instance.Camera.OpenStudio(App.Settings.useConcept);
            var root = Column(0);
            var touch = new VisualElement().Absolute(0, 0, 0, 0);
            touch.RegisterCallback<PointerDownEvent>(e =>
            {
                if (pointer != -1) return;
                pointer = e.pointerId;
                touch.CapturePointer(pointer);
                App.Instance.Camera.RotateStudio(Vector2.zero);
            });
            touch.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (pointer == e.pointerId) App.Instance.Camera.RotateStudio(e.deltaPosition);
            });
            touch.RegisterCallback<PointerUpEvent>(e =>
            {
                if (pointer == e.pointerId) { touch.ReleasePointer(pointer); pointer = -1; }
            });
            touch.RegisterCallback<PointerCaptureOutEvent>(e => { if (pointer == e.pointerId) pointer = -1; });
            var top = HRow(12).Pad(10, 18).NoShrink();
            top.Kids(IconButton("arrow_left", 44, Theme.HudBg, Theme.Text, () => OnBack()),
                Text(L("garage.open"), 19, Theme.Text, Weight.Bold), Spacer(),
                Text(L("garage.orbit"), 14, Theme.Text, Weight.Medium));
            selector = HRow(8);
            UpdateSelection();
            var row = HRow(12).Pad(12, 18).NoShrink();
            row.Kids(selector, Spacer(), Button(L("garage.drive"), BtnKind.Primary, () =>
            {
                App.Instance.Camera.CloseStudio();
                App.Instance.StartLesson(LessonCatalog.FreeDrive);
            }, "play").Size(null, 44));
            var gap = Spacer();
            gap.pickingMode = PickingMode.Ignore;
            root.Kids(touch, top, gap, row);
            return root;
        }

        void UpdateSelection()
        {
            selector.Clear();
            var concept = App.Settings.useConcept;
            selector.Kids(Chip("Marea GT", !concept, () => Select(false)), Chip("Car Concept", concept, () => Select(true)));
        }

        void Select(bool concept)
        {
            if (App.Settings.useConcept == concept) return;
            App.Settings.useConcept = concept;
            SaveSystem.Save();
            App.Instance.Camera.OpenStudio(concept);
            UpdateSelection();
        }

        public override bool OnBack()
        {
            App.SetPortrait(true);
            ui.Go(new HomeScreen());
            return true;
        }

        public override void OnHide() => App.Instance.Camera.CloseStudio();
    }
}
