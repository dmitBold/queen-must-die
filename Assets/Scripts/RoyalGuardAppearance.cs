using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Keep authored skeletons, Timeline bindings, props and interaction targets intact.
[DefaultExecutionOrder(10000)]
public sealed class RoyalGuardAppearance : MonoBehaviour
{
    [SerializeField] GameObject knight, helmet, visor;
    [SerializeField] Shader clothShader, shieldShader;
    [SerializeField] Texture2D insignia;
    [SerializeField] bool burned;
    [SerializeField] Transform companion;
    [SerializeField, Min(0)] float helmetLightIntensity;

    static readonly List<Object> resources = new();
    static Material cloth, shield;
    static int users;

    readonly List<(Transform source, Transform target)> joints = new();
    HumanPoseHandler sourcePose, targetPose;
    HumanPose pose;
    GameObject model;
    Visitors.RoyalGuardVisitor visitor;
    Light fill;
    Transform helmetShell;
    Vector3 shellCenter;

    void Start()
    {
        var original = GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(r => !companion || !r.transform.IsChildOf(companion)).ToArray();
        var source = GetComponent<Animator>();
        var bones = GetComponentsInChildren<Transform>(true)
            .Where(t => !companion || !t.IsChildOf(companion)).ToLookup(t => t.name);
        bool humanoid = !bones.Contains("pelvis");
        if (humanoid && (!source || !source.isHuman))
        {
            Debug.LogError("Missing guard skeleton", this);
            return;
        }

        users++;
        // BakeMesh includes inherited scale. Fit the helmet before applying the visitor scale.
        model = Instantiate(knight);
        model.name = "Royal Guard 02";
        var target = model.GetComponent<Animator>();
        target.enabled = false;
        var transforms = model.GetComponentsInChildren<Transform>(true);
        var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        FitHelmet(skins.First(r => r.name == "Knight_01_Helmet"), transforms.First(t => t.name == "head"));
        model.transform.SetParent(transform, false);
        if (helmetLightIntensity > 0)
        {
            fill = new GameObject("Helmet fill").AddComponent<Light>();
            fill.transform.SetParent(model.transform, false);
            fill.spotAngle = 78f;
            fill.innerSpotAngle = 52f;
            fill.type = LightType.Spot;
            fill.color = new Color(1f, .84f, .65f);
            fill.range = 1.35f;
            fill.intensity = helmetLightIntensity;
            fill.shadows = LightShadows.None;
        }

        if (TryGetComponent(out visitor))
            visitor.Bind(target);
        else if (humanoid)
        {
            source.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            target.Rebind();
            sourcePose = new HumanPoseHandler(source.avatar, transform);
            targetPose = new HumanPoseHandler(target.avatar, model.transform);
            var map = new Dictionary<Transform,Transform>();
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var a = source.GetBoneTransform((HumanBodyBones)i);
                var b = target.GetBoneTransform((HumanBodyBones)i);
                if (a && b) map[b] = a;
            }
            // Traverse parent first, including UpperChest, regardless of enum order.
            foreach (var t in transforms)
                if (map.TryGetValue(t, out var from)) joints.Add((from, t));
        }
        else
        {
            foreach (var t in transforms)
                if (t.name != "root" && !t.name.StartsWith("Knight_") && bones.Contains(t.name))
                    joints.Add((bones[t.name].First(), t));
        }

        foreach (var r in skins)
        {
            r.updateWhenOffscreen = true;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i]) continue;
                if (mats[i].name == "Knight_01_Cloth_02")
                    mats[i] = cloth ? cloth : cloth = Paint(mats[i], false);
                if (r.name == "Knight_01_Shield_Back")
                    mats[i] = shield ? shield : shield = Paint(mats[i], true);
            }
            r.sharedMaterials = mats;
        }
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            r.gameObject.layer = gameObject.layer;
            if (!burned) continue;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(.19f,.16f,.15f));
            r.SetPropertyBlock(block);
        }
        LateUpdate();
        if (visitor || companion) StabilizeCageCloth();
        foreach (var r in original) r.forceRenderingOff = true;
    }

    void StabilizeCageCloth()
    {
        // Keep the hem close to the legs during the cage's acceleration and stop.
        foreach (var fabric in model.GetComponentsInChildren<Cloth>(true))
        {
            fabric.worldVelocityScale = .05f;
            fabric.worldAccelerationScale = .05f;
            fabric.damping = .55f;
            var limits = fabric.coefficients;
            for (int i = 0; i < limits.Length; i++)
                limits[i].maxDistance *= .25f;
            fabric.coefficients = limits;
            fabric.ClearTransformMotion();
        }
    }

    void LateUpdate()
    {
        if (visitor) visitor.EvaluatePose(Time.deltaTime);
        if (sourcePose != null)
        {
            sourcePose.GetHumanPose(ref pose);
            targetPose.SetHumanPose(ref pose);
        }
        foreach (var (from, to) in joints)
        {
            if (sourcePose == null) to.SetPositionAndRotation(from.position, from.rotation);
            else to.position = from.position;
        }
        if (fill)
        {
            var offset = model.transform.TransformDirection(new Vector3(.29f, -.04f, .76f));
            fill.transform.SetPositionAndRotation(helmetShell.TransformPoint(shellCenter) + offset, Quaternion.LookRotation(-offset));
        }
    }

    void FitHelmet(SkinnedMeshRenderer old, Transform head)
    {
        var mesh = new Mesh();
        old.BakeMesh(mesh);
        var vertices = mesh.vertices;
        var bounds = new Bounds(old.transform.TransformPoint(vertices[0]), Vector3.zero);
        foreach (var p in vertices) bounds.Encapsulate(old.transform.TransformPoint(p));
        Destroy(mesh);
        old.enabled = false;
        var rig = new GameObject("Houndskull").transform;
        var shell = Instantiate(helmet, rig, false);
        Instantiate(visor, rig, false);
        var shellRenderer = shell.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Helmet_LOD0");
        helmetShell = shellRenderer.transform;
        shellCenter = helmetShell.GetComponent<MeshFilter>().sharedMesh.bounds.center;
        var box = shellRenderer.bounds;
        if (helmetLightIntensity > 0)
        {
            var finish = new MaterialPropertyBlock();
            finish.SetFloat("_Smoothness", .32f);
            foreach (var part in rig.GetComponentsInChildren<MeshRenderer>(true))
                part.SetPropertyBlock(finish);
        }
        // Fit in character space even for guards lying on their sides.
        var local = new Bounds(model.transform.InverseTransformPoint(bounds.center), Vector3.zero);
        foreach (var p in vertices)
            local.Encapsulate(model.transform.InverseTransformPoint(old.transform.TransformPoint(p)));
        float factor = local.size.x / box.size.x;
        rig.SetParent(model.transform, false);
        rig.localScale = Vector3.one * factor;
        rig.localPosition = local.center - box.center * factor;
        rig.SetParent(head, true);
    }

    Material Paint(Material original, bool isShield)
    {
        var result = new Material(original);
        resources.Add(result);
        var brush = new Material(isShield ? shieldShader : clothShader);
        if (isShield) brush.SetTexture("_Mark", insignia);
        var previous = RenderTexture.active;
        var maps = isShield ? new[]{"_BaseMap"} : new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap"};
        foreach (var key in maps)
        {
            var src = original.GetTexture(key);
            if (!src) continue;
            int size = Mathf.Min(src.width, 2048);
            var rt = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32,
                key == "_BaseMap" ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear)
                {useMipMap=true, autoGenerateMips=true, filterMode=FilterMode.Trilinear};
            resources.Add(rt);
            Graphics.Blit(src, rt, brush);
            result.SetTexture(key, rt);
        }
        RenderTexture.active = previous;
        Destroy(brush);
        return result;
    }

    void OnDestroy()
    {
        sourcePose?.Dispose();
        targetPose?.Dispose();
        if (ReferenceEquals(model, null) || --users != 0) return;
        foreach (var obj in resources) Destroy(obj);
        resources.Clear();
        cloth = shield = null;
    }
}
