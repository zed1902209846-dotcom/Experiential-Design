using UnityEngine;
using UnityEngine.UI;

namespace SolarSystemAR
{
    // A non-interactive layer below names, profile sheets, and the experiment dock.
    internal sealed class CardTrail
    {
        private readonly RectTransform canvas;
        private readonly GameObject path;
        private readonly RectTransform[] dots = new RectTransform[20];
        private readonly RectTransform left, right;

        public CardTrail()
        {
            canvas = ScanStyle.RectOf("ReturnPath", null);
            var root = canvas.gameObject.AddComponent<Canvas>();
            root.renderMode = RenderMode.ScreenSpaceOverlay;
            root.sortingOrder = 48;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720,1280);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            path = ScanStyle.RectOf("Path", canvas).gameObject;
            for (int i = 0; i < dots.Length; i++) dots[i] = Stroke();
            left = Stroke();
            right = Stroke();
            path.SetActive(false);
        }

        private RectTransform Stroke()
        {
            var rect = ScanStyle.RectOf("Dash",path.transform);
            var image = ScanStyle.Fill(rect,ScanStyle.Paper,4);
            image.raycastTarget = false;
            var shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.1f,.1f,.15f,.55f);
            shadow.effectDistance = new Vector2(1,-2);
            return rect;
        }

        private static void Segment(RectTransform dash, Vector2 center, Vector2 axis, float length, float width)
        {
            ScanStyle.Place(dash,center.x,center.y,length,width);
            dash.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg);
        }

        public void Draw(PlanetTapTarget target, Rect safe)
        {
            if (target == null || target.Planet == null)
            {
                if (path.activeSelf) path.SetActive(false);
                return;
            }
            var camera = Camera.main;
            if (camera == null) { path.SetActive(false); return; }
            Vector3 world = target.transform.position;
            Vector3 start = camera.WorldToScreenPoint(world);
            Vector3 end = camera.WorldToScreenPoint(target.HomePosition);
            if (start.z <= 0 || end.z <= 0) { path.SetActive(false); return; }
            Vector3 rim = camera.WorldToScreenPoint(world + camera.transform.right * target.Planet.BodyWorldBounds.extents.x);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,start,null,out var from);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,end,null,out var to);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,rim,null,out var edge);
            float radius = Vector2.Distance(from,edge);
            float gap = Vector2.Distance(from,to)-radius;
            if (gap < 55 || !safe.Contains(to) || !safe.Contains(from))
            {
                path.SetActive(false);
                return;
            }
            if (!path.activeSelf) path.SetActive(true);
            Vector2 direction = (to-from).normalized;
            Vector2 bend = new Vector2(-direction.y,direction.x);
            if (bend.y < 0) bend = -bend;
            from += direction*(radius+13);
            Vector2 mid = (from+to)*.5f + bend*Mathf.Min(110,gap*.42f);
            int count = Mathf.Clamp(Mathf.RoundToInt(gap/24),2,dots.Length);
            for (int i=0; i<dots.Length; i++)
            {
                dots[i].gameObject.SetActive(i<count);
                if (i>=count) continue;
                float t = i/(float)count;
                Vector2 a = Vector2.Lerp(from,mid,t), b = Vector2.Lerp(mid,to,t);
                Segment(dots[i],Vector2.Lerp(a,b,t),b-a,10,6);
            }
            Vector2 axis = (mid-to).normalized;
            Vector2 normal = new Vector2(-axis.y,axis.x);
            Vector2 l = axis*12 + normal*10, r = axis*12 - normal*10;
            Segment(left,to+l,l,34,7);
            Segment(right,to+r,r,34,7);
        }

        public void Dispose() { if (canvas != null) Object.Destroy(canvas.gameObject); }
    }
}
