using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// [스텁] 방·테이블·조명·딜러. 테이블/HUD 담당 에이전트가 교체한다.
    /// </summary>
    public sealed class TableView : GameModule
    {
        protected override void Build()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.08f, 0.08f, 0.1f);

            var lightGo = new GameObject("Spotlight");
            lightGo.transform.SetParent(Rig.TableRoot, false);
            lightGo.transform.position = new Vector3(0f, 4.5f, 0.2f);
            lightGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var spot = lightGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 10f;
            spot.spotAngle = 75f;
            spot.intensity = 3f;
            spot.color = new Color(1f, 0.88f, 0.7f);
            spot.shadows = LightShadows.Soft;

            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "Table";
            table.transform.SetParent(Rig.TableRoot, false);
            table.transform.localPosition = new Vector3(0f, -0.1f, 0.8f);
            table.transform.localScale = new Vector3(6f, 0.2f, 4f);
            table.GetComponent<Renderer>().sharedMaterial = Materials.Lit(Theme.Felt, 0f, 0.1f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Dealer";
            body.transform.SetParent(Rig.DealerAnchor, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(1.1f, 1.2f, 0.7f);
            body.GetComponent<Renderer>().sharedMaterial = Materials.Lit(new Color(0.08f, 0.07f, 0.08f));
        }
    }
}
