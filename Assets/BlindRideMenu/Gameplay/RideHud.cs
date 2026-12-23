using System;
using BlindRide.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BlindRide.Gameplay
{
    public sealed class RideHud : MonoBehaviour
    {
        private readonly Color navy = new Color32(18, 25, 39, 235);
        private readonly Color gold = new Color32(255, 181, 46, 255);
        private readonly Color muted = new Color32(181, 195, 211, 255);
        private GameObject canvasObject, overlay;
        private TextMeshProUGUI timer, status, voice, signal, overlayTitle, overlayBody;
        private Button resume;
        private RideRole role;
        private TMP_FontAsset font;
        private Action leave;
        private RideRouteMap routeMap;
        public bool MenuOpen => overlay != null && overlay.activeSelf;
        public bool MapExpanded => routeMap != null && routeMap.Expanded;

        public void Build(RideRole localRole, Action leaveAction, Transform vehicle, RideParkingTarget parkingTarget)
        {
            role = localRole;
            leave = leaveAction;
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            canvasObject = new GameObject("Multiplayer Ride HUD", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var root = canvasObject.transform;

            Color roleColor = role == RideRole.BlindDriver ? gold :
                role == RideRole.DeafPassenger ? new Color32(103, 196, 224, 255) : new Color32(228, 127, 144, 255);
            var card = Panel(root, "Role panel", new Vector2(0,1), new Vector2(0,1),
                new Vector2(30,-30), new Vector2(435,125), navy);
            Panel(card, "Role Accent", new Vector2(0,1), new Vector2(0,1), Vector2.zero, new Vector2(435,5), roleColor);
            Label(card, "Role", BlindRideMenu.RoleName(role).ToUpperInvariant(), new Vector2(18,-11), new Vector2(399,34), 25, roleColor, true);
            status = Label(card,"Status","Connecting to the ride...",new Vector2(18,-50),new Vector2(399,35),21,Color.white,false);
            voice = Label(card,"Voice","",new Vector2(18,-85),new Vector2(399,30),19,muted,false);

            var clock = Panel(root,"Timer panel",new Vector2(1,1),new Vector2(1,1),new Vector2(-30,-30),new Vector2(236,92),navy);
            Label(clock,"Caption","TEAM TIME",new Vector2(16,-8),new Vector2(204,27),18,muted,true,TextAlignmentOptions.Center);
            timer=Label(clock,"Timer","00:00.0",new Vector2(12,-34),new Vector2(212,52),36,Color.white,true,TextAlignmentOptions.Center);

            string controls = role == RideRole.BlindDriver ? "W / S  ACCELERATE & BRAKE    A / D  STEER   " :
                role == RideRole.DeafPassenger ? "MOUSE  LOOK    HOLD TAB  LOOK BACK   " :
                "1 LEFT   2 STRAIGHT   3 RIGHT   4 STOP   5 REVERSE   6 PARK   0 CLEAR   M MAP";
            float width=role==RideRole.MuteBackseat?1220:820;
            var help = Panel(root,"Controls",new Vector2(.5f,0),new Vector2(.5f,0),
                new Vector2(0,30),new Vector2(width,60),navy);
            var helpText = Label(help,"Instructions",controls,new Vector2(12,-4),new Vector2(width-24,52),20,Color.white,true,TextAlignmentOptions.Center);
            helpText.textWrappingMode = TextWrappingModes.NoWrap;

            if (role == RideRole.MuteBackseat)
            {
                var signalBox=Panel(root,"Gesture",new Vector2(.5f,0),new Vector2(.5f,0),
                    new Vector2(0,106),new Vector2(410,78),navy);
                Label(signalBox,"Signal caption","YOUR GESTURE",
                    new Vector2(12,-5),new Vector2(386,28),18,muted,true,TextAlignmentOptions.Center);
                signal=Label(signalBox,"Signal","NO SIGNAL",new Vector2(12,-32),new Vector2(386,42),31,gold,true,TextAlignmentOptions.Center);
            }

            var exitHint=Panel(root,"Menu hint",new Vector2(1,0),new Vector2(1,0),new Vector2(-30,30),new Vector2(140,40),navy);
            Label(exitHint,"Escape","ESC  MENU",new Vector2(8,-3),new Vector2(124,33),17,muted,true,TextAlignmentOptions.Center);

            if (role == RideRole.MuteBackseat)
            {
                routeMap = canvasObject.AddComponent<RideRouteMap>();
                routeMap.Build(root, font, vehicle, parkingTarget);
            }

            var layer=Panel(root,"Ride menu",new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(680,400),navy);
            overlay=layer.gameObject;
            overlayTitle=Label(layer,"Title","RIDE MENU",new Vector2(36,-28),new Vector2(608,70),48,Color.white,true,TextAlignmentOptions.Center);
            overlayBody=Label(layer,"Message","The team ride continues while this menu is open.",new Vector2(42,-115),new Vector2(596,90),26,muted,false,TextAlignmentOptions.Center);
            resume=MakeButton(layer,"Resume","RESUME",new Vector2(80,-220),new Vector2(520,62),gold,Color.black,()=>ToggleMenu(false));
            MakeButton(layer,"Leave","RETURN TO MAIN MENU",new Vector2(80,-302),new Vector2(520,62),new Color32(55,69,89,255),Color.white,()=>leave?.Invoke());
            overlay.SetActive(false);

            if(EventSystem.current==null)
            {
                var events=new GameObject("Ride EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
                events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        public void SetStatus(string text) { if(status!=null) status.text=text; }
        public void SetVoice(string text) { if(voice!=null) voice.text=text; }
        public void SetGesture(RideGesture gesture)
        {
            if(signal!=null)signal.text=gesture==RideGesture.Clear?"NO SIGNAL":gesture.ToString().ToUpperInvariant();
        }
        public void SetTime(float elapsed)
        {
            if(timer==null)return;
            int minutes=(int)elapsed/60;
            timer.text=minutes.ToString("00")+":"+(elapsed%60).ToString("00.0",System.Globalization.CultureInfo.InvariantCulture);
        }

        public void ToggleMenu(bool open)
        {
            if(overlay==null)return;
            if (open) CloseMap();
            overlay.SetActive(open);
            Cursor.lockState=open?CursorLockMode.None:CursorLockMode.Locked;
            Cursor.visible=open;
        }

        public void ShowResult(string title,string message)
        {
            routeMap?.Hide();
            overlayTitle.text=title;
            overlayBody.text=message;
            resume.interactable=false;
            ToggleMenu(true);
        }

        public void ToggleMap() => routeMap?.SetExpanded(!MapExpanded);
        public void CloseMap() => routeMap?.SetExpanded(false);

        private RectTransform Panel(Transform parent,string name,Vector2 anchor,Vector2 pivot,Vector2 position,Vector2 size,Color color)
        {
            var t=Rect(parent,name,anchor,pivot,position,size);
            var image=t.gameObject.AddComponent<Image>();
            image.color=color;image.raycastTarget=false;
            return t;
        }

        private RectTransform Rect(Transform parent,string name,Vector2 anchor,Vector2 pivot,Vector2 position,Vector2 size)
        {
            var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(parent,false);t.anchorMin=t.anchorMax=anchor;t.pivot=pivot;t.anchoredPosition=position;t.sizeDelta=size;
            return t;
        }

        private TextMeshProUGUI Label(Transform p,string n,string value,Vector2 pos,Vector2 size,float fontSize,Color color,
            bool bold,TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft)
        {
            var t=Rect(p,n,new Vector2(0,1),new Vector2(0,1),pos,size);
            var label=t.gameObject.AddComponent<TextMeshProUGUI>();
            label.font=font;label.text=value;label.fontSize=fontSize;label.color=color;
            label.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            label.alignment=align;label.raycastTarget=false;label.overflowMode=TextOverflowModes.Ellipsis;
            return label;
        }

        private Button MakeButton(Transform p,string name,string label,Vector2 pos,Vector2 size,Color color,Color ink,Action click)
        {
            var rect=Panel(p,name,new Vector2(0,1),new Vector2(0,1),pos,size,color);
            var img=rect.GetComponent<Image>();img.raycastTarget=true;img.color=Color.white;
            var b=rect.gameObject.AddComponent<Button>();b.targetGraphic=img;
            var colors=b.colors;colors.normalColor=color;colors.highlightedColor=Color.Lerp(color,Color.white,.25f);
            colors.pressedColor=Color.Lerp(color,Color.black,.2f);colors.disabledColor=new Color32(60,65,74,255);b.colors=colors;
            Label(rect,"Label",label,new Vector2(8,0),new Vector2(size.x-16,size.y),24,ink,true,TextAlignmentOptions.Center);
            b.onClick.AddListener(()=>click());
            return b;
        }

        private void OnDestroy()
        {
            if(canvasObject!=null) Destroy(canvasObject);
        }
    }
}
