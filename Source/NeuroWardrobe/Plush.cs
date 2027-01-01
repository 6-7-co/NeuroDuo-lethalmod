using System;
using System.IO;
using LethalLib.Modules;
using UnityEngine;

namespace NeuroWardrobe;

internal static class Plush
{
    internal const string Title = "Vedal987";

    private static Mesh ReadMesh(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        if (reader.ReadUInt32() != 0x37383956) throw new InvalidDataException("Invalid plush header");
        int count = reader.ReadInt32(), faces = reader.ReadInt32();
        if (count < 3 || count > ushort.MaxValue || faces < 1 || faces > 100000 ||
            reader.BaseStream.Length != 12 + count * 20 + faces * 6)
            throw new InvalidDataException("Invalid plush geometry");

        var vertices = new Vector3[count];
        var uv = new Vector2[count];
        for (int i = 0; i < count; ++i)
        {
            vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        }
        var indices = new int[faces * 3];
        for (int i = 0; i < indices.Length; ++i)
        {
            indices[i] = reader.ReadUInt16();
            if (indices[i] >= count) throw new InvalidDataException("Invalid plush index");
        }
        var mesh = new Mesh { name = Title, vertices = vertices, uv = uv, triangles = indices };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Texture2D Texture(string path)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        if (!tex.LoadImage(File.ReadAllBytes(path))) throw new InvalidDataException(path);
        tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }

    internal static void Register(string folder)
    {
        var mesh = ReadMesh(Path.Combine(folder, Title + ".mesh"));
        var fabric = Texture(Path.Combine(folder, "Terry.png"));
        var icon = Texture(Path.Combine(folder, "Toy.png"));
        var shader = Shader.Find("HDRP/Lit");
        if (!shader) throw new InvalidOperationException("Missing HDRP/Lit for Vedal987");
        var mat = new Material(shader) { name = "Terry" };
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BaseColorMap", fabric);
        mat.SetFloat("_Smoothness", .11f);
        mat.SetFloat("_Metallic", 0);

        var root = NetworkPrefabs.CreateNetworkPrefab("NeuroWardrobe_Vedal987");
        // The inactive LethalLib parent keeps the template out of the scene.
        // Live clones must be discoverable by game object searches and saves.
        root.hideFlags = HideFlags.None;
        // GrabbableObject reparents props locally on every peer during pickup.
        root.GetComponent<Unity.Netcode.NetworkObject>().AutoObjectParentSync = false;
        root.layer = 6;
        root.tag = "PhysicsProp";
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = root.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = mat;
        var box = root.AddComponent<BoxCollider>();
        box.center = mesh.bounds.center;
        box.size = mesh.bounds.size;
        var body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1;

        var node = new GameObject("ScanNode", typeof(BoxCollider)) { layer = 22 };
        node.transform.SetParent(root.transform, false);
        node.transform.localPosition = box.center;
        node.GetComponent<BoxCollider>().size = box.size;
        node.GetComponent<BoxCollider>().isTrigger = true;
        var scan = node.AddComponent<ScanNodeProperties>();
        scan.nodeType = 2;
        scan.headerText = Title;
        scan.subText = "";
        scan.requiresLineOfSight = true;
        scan.minRange = 1;
        scan.maxRange = 13;

        var item = ScriptableObject.CreateInstance<Item>();
        item.name = "NeuroWardrobe_" + Title;
        item.itemName = Title;
        item.itemId = 987515;
        item.spawnPrefab = root;
        item.weight = 1.01f;
        item.isScrap = true;
        item.minValue = 36;
        item.maxValue = 74;
        item.requiresBattery = false;
        item.canBeGrabbedBeforeGameStart = true;
        item.grabAnim = "Grab";
        item.pocketAnim = item.throwAnim = item.useAnim = "";
        item.toolTips = Array.Empty<string>();
        item.meshVariants = Array.Empty<Mesh>();
        item.materialVariants = Array.Empty<Material>();
        item.clinkAudios = Array.Empty<AudioClip>();
        item.restingRotation = Vector3.zero;
        item.verticalOffset = .012f - mesh.bounds.min.y;
        item.positionOffset = new Vector3(0, -.035f, .08f);
        item.rotationOffset = new Vector3(0, 15, 0);
        item.itemIcon = Sprite.Create(icon, new Rect(0, 0, icon.width, icon.height), new Vector2(.5f, .5f));
        var prop = root.AddComponent<PhysicsProp>();
        prop.itemProperties = item;
        prop.mainObjectRenderer = renderer;
        prop.propBody = body;
        prop.grabbable = prop.grabbableToEnemies = true;
        Items.RegisterScrap(item, 14, Levels.LevelTypes.All);
        Debug.Log($"VEDAL registered {mesh.vertexCount} vertices, size {mesh.bounds.size}");
    }
}
