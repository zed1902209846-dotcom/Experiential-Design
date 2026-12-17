using UnityEngine;
using UnityEngine.UI;
using static SolarSystemAR.ScanStyle;

namespace SolarSystemAR
{
    /// ScanScene uses the same safe-area coordinates as the cards, quiz and lab.
    /// The legacy labels remain available to the standalone AR scenes.
    public class ARScanUIController : MonoBehaviour
    {
        [SerializeField] private Text statusText;
        [SerializeField] private GameObject scanFrame;
        [SerializeField] private Text hintLabel;
        [SerializeField] private string foundHint = "Tap for facts. Pinch to resize.";
        [SerializeField] private string sunHint = "Move a planet around the Sun.";
        [SerializeField] private string lostHint = "Point the camera at your planet cards";
        [SerializeField] private string lostStatus = "Scanning for planet cards...";

        private RectTransform canvas, back, help, guide, controls, returnButton, frame, popup, dialog, star;
        private Text heading, detail, returnLabel, instructions;
        private Image move, spin;
        private PlanetAnnotations planets;
        private SunQuizMode quiz;
        private GravityJumpComparison lab;
        private PlanetInfoDrawer drawer;
        private bool scanning, sunlight, quizActive, spinMode;
        private float scanStart, until;
        private string notice;
        private PlanetTapTarget candidate;
        private string candidateName;
        private string namedReturn;
        public bool SpinMode => spinMode;
        public bool Blocked => quizActive || (popup != null && popup.gameObject.activeSelf);
        private CardTrail trail;
        private GestureTutorialPreview preview;
        private float welcomeStart;
        private int welcomeStep = -1;
        private bool welcome;

        public void BeginMuseumGuide()
        {
            if (canvas == null) Build();
            OnTrackingLost();
        }

        private void Build()
        {
            planets = GetComponent<PlanetAnnotations>();
            quiz = GetComponent<SunQuizMode>();
            lab = GetComponent<GravityJumpComparison>();
            drawer = GetComponent<PlanetInfoDrawer>();
            var original = statusText != null && statusText.canvas != null
                ? statusText.canvas.rootCanvas.transform : transform.parent;
            foreach (string key in new[] { "Hint", "Status", "Banner", "ScanFrame", "BackButton" })
            {
                var old = original != null ? original.Find(key) : null;
                if (old != null) old.gameObject.SetActive(false);
            }
            canvas = RectOf("ScanHUD",null);
            var root = canvas.gameObject.AddComponent<Canvas>();
            root.renderMode = RenderMode.ScreenSpaceOverlay;
            root.sortingOrder = 60;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720,1280);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            frame = RectOf("CameraFrame",canvas);
            for (int i = 0; i < 4; i++)
            {
                var corner = Icon(frame,"Corner",86).rectTransform;
                corner.anchorMin = corner.anchorMax = new Vector2(i == 1 || i == 2 ? 1 : 0, i < 2 ? 1 : 0);
                corner.anchoredPosition = Vector2.zero;
                corner.localRotation = Quaternion.Euler(0,0,-90*i);
            }
            trail = new CardTrail();
            back = Action(canvas,"Back",null,Paper,Back,94,94,30,true).rectTransform;
            help = Action(canvas,"Help",null,Paper,ShowHelp,94,94,30,true).rectTransform;
            guide = RectOf("StarGuide",canvas);
            Fill(guide,Paper,40,true);
            star = Icon(guide,"Star",88).rectTransform;
            star.localRotation = Quaternion.Euler(0,0,9);
            heading = Copy(guide,"",36,true);
            detail = Copy(guide,"",25);
            heading.alignment = detail.alignment = TextAnchor.MiddleLeft;
            preview = RectOf("StarDemo",guide).gameObject.AddComponent<GestureTutorialPreview>();
            preview.raycastTarget = false;
            preview.gameObject.SetActive(false);
            welcome = gameObject.scene.name == SceneNavigator.Scan;
            welcomeStart = Time.unscaledTime;
            controls = RectOf("GestureMode",canvas);
            Fill(controls,Lilac,48,true);
            controls.sizeDelta = new Vector2(376,100);
            move = Action(controls,"Move","Move",Mint,()=>SetMode(false),178,86);
            spin = Action(controls,"Spin","Spin",Lilac,()=>SetMode(true),170,86);
            move.rectTransform.anchoredPosition = new Vector2(-92,0);
            spin.rectTransform.anchoredPosition = new Vector2(96,0);
            returnButton = Action(canvas,"Return","Back to card",Honey,ReturnPlanet,270,96,31,true).rectTransform;
            returnLabel = returnButton.GetComponentInChildren<Text>();
            popup = RectOf("HowToPlay",canvas);
            popup.anchorMin = Vector2.zero;
            popup.anchorMax = Vector2.one;
            popup.offsetMin = popup.offsetMax = Vector2.zero;
            popup.gameObject.AddComponent<Image>().color = new Color(.10f,.13f,.23f,.48f);
            dialog = RectOf("HelpCard",popup);
            dialog.sizeDelta = new Vector2(622,566);
            Fill(dialog,Paper,44,true);
            Icon(dialog,"Star",98,0,211);
            Place(Copy(dialog,"How to play",46,true).rectTransform,0,126,532,76);
            instructions = Copy(dialog,"",30);
            Place(instructions.rectTransform,0,-20,554,235);
            Action(dialog,"Close","Got it",Mint,HideHelp,228,90,32).rectTransform.anchoredPosition = new Vector2(0,-202);
            popup.gameObject.SetActive(false);
            SetMode(false);
        }

        private void ShowHelp()
        {
            instructions.text = quizActive
                ? "Keep the Sun card in view.\nAdd one planet card to answer.\nHold it still until the answer appears.\nTap Explore to go back."
                : "Scan a card. Tap a planet for facts.\nMove: drag. Spin: drag to turn.\nPinch to resize. Yellow returns it.\nOpen Planet Lab to compare.\nPick two: tap two planets or names.";
            popup.gameObject.SetActive(true);
        }

        private void HideHelp() => popup.gameObject.SetActive(false);

        private void Back()
        {
            if (lab != null && lab.Picking) lab.CancelPicking();
            else if (quizActive) quiz.SetActive(false);
            else if (planets != null && planets.IsOpen) planets.Close();
            else GoBack();
        }

        private void SetMode(bool spinSelected)
        {
            spinMode = spinSelected;
            move.color = spinMode ? Lilac : Mint;
            spin.color = spinMode ? Mint : Lilac;
            until = 0;
        }

        private void Notify(string text, float seconds = 3)
        {
            notice = text;
            until = Time.unscaledTime + seconds;
        }

        private void ReturnPlanet()
        {
            if (candidate == null || Blocked) return;
            candidate.ReturnToCard();
            Notify(candidateName + " is back!",1.6f);
        }

        private void LateUpdate()
        {
            if (canvas == null) return;
            Rect safe = Safe(canvas);
            if (safe.width < 1 || safe.height < 1) return;
            float scale = Scale(safe);
            float pad = Gutter(safe);
            float left = safe.xMin + pad, right = safe.xMax - pad, bottom = safe.yMin + pad;
            back.localScale = help.localScale = dialog.localScale = Vector3.one * scale;
            float y = safe.yMax - pad - 52*scale;
            back.anchoredPosition = new Vector2(left+47*scale,y);
            help.anchoredPosition = new Vector2(right-47*scale,y);
            dialog.anchoredPosition = safe.center;
            frame.gameObject.SetActive(scanning && !quizActive);
            Rect tools = lab != null ? lab.ToolArea : Rect.zero;
            bool stacked = !scanning && tools.width > 0;
            if (welcome && (Blocked || stacked || (lab != null && lab.StripVisible) ||
                spinMode || (drawer != null && drawer.Showing))) EndWelcome();
            guide.gameObject.SetActive(!quizActive && !stacked && (lab == null || !lab.StripVisible));
            controls.gameObject.SetActive(!scanning && !quizActive);
            bool compact = Compact(safe);
            candidate = planets != null ? planets.ReturnCandidate(out candidateName) : null;
            bool showReturn = !scanning && !quizActive && candidate != null;
            returnButton.gameObject.SetActive(showReturn);
            trail.Draw(showReturn && !Blocked && !candidate.IsDragging && planets.TrackedCount == 1 ? candidate : null, safe);
            if (quizActive) return;

            if (scanning)
            {
                float w = Mathf.Min(safe.width*.65f,safe.height*.425f);
                Place(frame,safe.center.x,safe.center.y+16,w,w*1.19f);
                float t = Time.unscaledTime-scanStart;
                heading.text = "Scan a planet card";
                detail.text = t > 11 ? "Glare? Tilt the screen a little." : t > 5 ? "Move back to see the whole card." : "Fit the card inside the frame.";
                LayoutGuide(Mathf.Min((right-left)/scale,590),144,safe.center.x,bottom+72*scale,scale);
                AnimateWelcome(0);
                return;
            }

            bool pair = lab != null && lab.SecondPlanetId != null;
            heading.text = spinMode ? "Drag to spin" : "Drag to move";
            detail.text = Time.unscaledTime < until ? notice : sunlight && !pair ? "Move around the Sun."
                : pair || (drawer != null && drawer.Showing) ? "Pinch to resize." : "Tap for facts.";
            if (showReturn)
            {
                if (planets.TrackedCount > 1 && namedReturn != candidateName)
                {
                    namedReturn = candidateName;
                    returnLabel.text = "Return " + candidateName;
                }
                if (planets.TrackedCount == 1) { returnLabel.text = "Back to card"; namedReturn = null; }
            }
            if (stacked)
            {
                scale = tools.width / ToolWidth;
                controls.localScale = returnButton.localScale = Vector3.one * scale;
                Place(controls, tools.center.x, tools.yMax - 98*scale, ToolWidth, 196);
                Place(move.rectTransform, 0, 46, ToolWidth-16, 86);
                Place(spin.rectTransform, 0, -46, ToolWidth-16, 86);
                returnButton.anchoredPosition = new Vector2(tools.center.x, tools.yMin + 48*scale);
                return;
            }

            controls.sizeDelta = new Vector2(376,100);
            Place(move.rectTransform,-92,0,178,86);
            Place(spin.rectTransform,96,0,170,86);
            scale = DockScale(safe);
            controls.localScale = returnButton.localScale = Vector3.one * scale;
            if (compact)
            {
                LayoutGuide((right-left)/scale,88,safe.center.x,bottom+156*scale,scale);
                controls.anchoredPosition = new Vector2(showReturn ? left+188*scale : safe.center.x,bottom+50*scale);
                returnButton.anchoredPosition = new Vector2(right-135*scale,bottom+50*scale);
            }
            else
            {
                float mid = bottom+59*scale;
                float width = Mathf.Min(860,(right-left)/scale-295);
                LayoutGuide(width,118,left+width*scale/2,mid,scale,398);
                controls.anchoredPosition = new Vector2(left+(width-199)*scale,mid);
                returnButton.anchoredPosition = new Vector2(right-135*scale,mid);
            }
            if (showReturn && welcome) EndWelcome();
            AnimateWelcome(compact ? 0 : 398);
        }

        // A short, non-modal lesson in the normal hint area, once per scanner visit.
        private void AnimateWelcome(float reserve)
        {
            if (!welcome) return;
            float t = Time.unscaledTime - welcomeStart;
            if (t >= 7.4f) { EndWelcome(); return; }
            int step = t < 2.4f ? 0 : t < 4.85f ? 1 : 2;
            if (step != welcomeStep)
            {
                welcomeStep = step;
                preview.gameObject.SetActive(true);
                preview.Play(step == 0 ? PlanetGesture.Scan : step == 1 ? PlanetGesture.Move : PlanetGesture.Resize);
            }
            float beat = t - (step == 0 ? 0 : step == 1 ? 2.4f : 4.85f);
            float bounce = Mathf.Sin(Mathf.Clamp01(beat / .62f) * Mathf.PI);
            star.anchoredPosition += Vector2.up * (bounce * 13f + 3f * Mathf.Sin(t * 5f));
            star.localRotation = Quaternion.Euler(0,0,7f + 12f * Mathf.Sin(t*5f));
            star.localScale = Vector3.one * (1 + bounce * .1f);
            var size = guide.sizeDelta;
            float available = size.x - reserve;
            float demoScale = Mathf.Min(size.y / 155f, available / 770f);
            float start = star.anchoredPosition.x + star.sizeDelta.x * .5f + 12;
            float right = size.x * .5f - reserve;
            float textWidth = right - start - 210 * demoScale;
            preview.rectTransform.localScale = Vector3.one * demoScale;
            Place(preview.rectTransform, right - 105 * demoScale, 0, 210, 144);
            heading.text = step == 0 ? "Scan a card" : step == 1 ? "Drag to move" : "Pinch to resize";
            detail.text = step == 0 ? "Fit it inside the frame." : step == 1 ? "Use one finger." : "Use two fingers.";
            Place(heading.rectTransform,start + textWidth/2,17,textWidth,48);
            Place(detail.rectTransform,start + textWidth/2,-19,textWidth,36);
        }

        private void EndWelcome()
        {
            welcome = false;
            preview.gameObject.SetActive(false);
            star.localRotation = Quaternion.Euler(0,0,9);
            star.localScale = Vector3.one;
        }

        private void LayoutGuide(float width, float height, float x, float y, float scale, float reserve = 0)
        {
            guide.localScale = Vector3.one*scale;
            Place(guide,x,y,width,height);
            float size = Mathf.Min(height-15,94);
            Place(star,-width/2 + size/2 + 15,0,size,size);
            float start = -width/2+size+32;
            float space = width/2-reserve-12-start;
            if (height < 90)
            {
                Place(heading.rectTransform,start+space*.215f,0,space*.43f,74);
                Place(detail.rectTransform,start+space*.72f,0,space*.56f,74);
            }
            else
            {
                Place(heading.rectTransform,start+space/2,19,space,58);
                Place(detail.rectTransform,start+space/2,-21,space,43);
            }
        }

        public void OnMuseumCardFound(string name, bool pairReady)
        {
            if (welcome && Time.unscaledTime - welcomeStart < 2.4f)
                welcomeStart = Time.unscaledTime - 2.4f;
            scanning = false;
            Notify(pairReady ? "Pick an experiment!" : "Tap " + name + " for facts.");
        }

        public void OnMuseumProfileOpened(string id)
        {
            if (id == "sun") { Notify("Add a planet to see day and night."); return; }
            Notify(id == "earth" ? "Add Mars to compare." : id == "mars" ? "Add Earth to compare." : "Add a second planet.",5);
        }

        public void OnMuseumCardLost(string name, bool any, bool interrupted)
        {
            if (!any) OnTrackingLost();
            else Notify(interrupted ? "Add " + name + " to retry." : "Bring " + name + " back.");
        }

        public void SetQuizMode(bool on) { quizActive = on; until = 0; }
        public void SetSunlight(bool active) => sunlight = active;

        public void OnTrackingFound()
        {
            scanning = false;
            if (scanFrame != null) scanFrame.SetActive(false);
            if (hintLabel != null) hintLabel.text = sunlight ? sunHint : foundHint;
            if (statusText != null) statusText.text = "";
        }
        public void OnTrackingLost()
        {
            scanning = true;
            scanStart = Time.unscaledTime;
            sunlight = false;
            if (canvas != null) { SetMode(false); return; }
            if (scanFrame != null) scanFrame.SetActive(true);
            if (hintLabel != null) hintLabel.text = lostHint;
            if (statusText != null) statusText.text = lostStatus;
        }
        public void GoBack() => SceneNavigator.GoTo(SceneNavigator.MainMenu);
        private void OnDestroy() { if (canvas != null) Destroy(canvas.gameObject); trail?.Dispose(); }
    }
}
