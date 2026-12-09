#if TOOLS
using Godot;
using GodotMmd.Core.IO;
using GodotMmd.Core.Pmx;
using GodotMmd.Core.Physics;
using GArray = Godot.Collections.Array;
using GDictionary = Godot.Collections.Dictionary;
using NVector3 = System.Numerics.Vector3;

namespace GodotMmd;

internal static class PmxSceneBuilder
{
    public static MmdModel Build(PmxDocument document, string resourcePath, string absolutePath, float scale, bool physicsEnabled)
    {
        var root = new MmdModel
        {
            Name = SafeName(document.NameLocal, "MmdModel"),
            ModelScale = scale,
            PhysicsEnabled = physicsEnabled,
            PmxSourceData = File.ReadAllBytes(absolutePath)
        };
        root.SetMeta("mmd_source", resourcePath);

        var skeleton = BuildSkeleton(document, scale);
        AddOwned(root, skeleton);
        var mesh = BuildMesh(document, absolutePath, scale);
        AddOwned(skeleton, mesh, root);
        mesh.Skeleton = mesh.GetPathTo(skeleton);
        root.Skeleton = skeleton;
        root.Mesh = mesh;

        var physics = new MmdPhysicsController
        {
            Name = "MmdPhysics",
            Enabled = physicsEnabled,
            ModelScale = scale,
            Skeleton = skeleton,
            Definition = BuildPhysicsDefinition(document, scale)
        };
        AddOwned(root, physics);
        root.Physics = physics;
        return root;
    }

    private static Skeleton3D BuildSkeleton(PmxDocument document, float scale)
    {
        var skeleton = new Skeleton3D { Name = "Skeleton3D" };
        for (var i = 0; i < document.Bones.Count; i++)
            skeleton.AddBone(SafeName(document.Bones[i].NameLocal, $"Bone_{i}"));
        for (var i = 0; i < document.Bones.Count; i++)
        {
            var bone = document.Bones[i];
            if (bone.ParentIndex >= 0 && bone.ParentIndex < document.Bones.Count && bone.ParentIndex != i)
                skeleton.SetBoneParent(i, bone.ParentIndex);
            var parentPosition = bone.ParentIndex >= 0 && bone.ParentIndex < document.Bones.Count
                ? document.Bones[bone.ParentIndex].Position
                : NVector3.Zero;
            skeleton.SetBoneRest(i, new Transform3D(Basis.Identity, ToGodot(bone.Position - parentPosition, scale)));
            skeleton.SetBonePosePosition(i, ToGodot(bone.Position - parentPosition, scale));
        }
        return skeleton;
    }

    private static MeshInstance3D BuildMesh(PmxDocument document, string absolutePath, float scale)
    {
        var arrayMesh = new ArrayMesh { ResourceName = SafeName(document.NameLocal, "MmdMesh"), BlendShapeMode = Mesh.BlendShapeMode.Relative };
        var vertexMorphs = document.Morphs.Where(morph => morph.Kind == PmxMorphKind.Vertex).ToArray();
        foreach (var morph in vertexMorphs)
            arrayMesh.AddBlendShape(SafeName(morph.NameLocal, "Morph"));

        var positions = document.Vertices.Select(vertex => ToGodot(vertex.Position, scale)).ToArray();
        var normals = document.Vertices.Select(vertex => ToGodotDirection(vertex.Normal)).ToArray();
        var uvs = document.Vertices.Select(vertex => new Vector2(vertex.Uv.X, vertex.Uv.Y)).ToArray();
        var bones = new int[document.Vertices.Count * 4];
        var weights = new float[document.Vertices.Count * 4];
        for (var vertexIndex = 0; vertexIndex < document.Vertices.Count; vertexIndex++)
        {
            var fallback = document.Vertices[vertexIndex].Deform.GetLinearSkinningFallback();
            for (var influence = 0; influence < 4; influence++)
            {
                bones[vertexIndex * 4 + influence] = Math.Max(0, fallback.Bones[influence]);
                weights[vertexIndex * 4 + influence] = GetComponent(fallback.Weights, influence);
            }
        }

        var indexOffset = 0;
        foreach (var material in document.Materials)
        {
            var count = Math.Clamp(material.IndexCount, 0, document.Indices.Count - indexOffset);
            var indices = new int[count];
            for (var i = 0; i + 2 < count; i += 3)
            {
                indices[i] = document.Indices[indexOffset + i];
                indices[i + 1] = document.Indices[indexOffset + i + 2];
                indices[i + 2] = document.Indices[indexOffset + i + 1];
            }
            var sourceVertices = indices.Distinct().ToArray();
            var remap = sourceVertices.Select((source, index) => (source, index)).ToDictionary(item => item.source, item => item.index);
            var localIndices = indices.Select(index => remap[index]).ToArray();
            var localPositions = sourceVertices.Select(index => positions[index]).ToArray();
            var localNormals = sourceVertices.Select(index => normals[index]).ToArray();
            var localUvs = sourceVertices.Select(index => uvs[index]).ToArray();
            var localBones = sourceVertices.SelectMany(index => bones.AsSpan(index * 4, 4).ToArray()).ToArray();
            var localWeights = sourceVertices.SelectMany(index => weights.AsSpan(index * 4, 4).ToArray()).ToArray();
            var morphArrays = BuildMorphArrays(document, vertexMorphs, sourceVertices, scale);
            var arrays = NewSurfaceArrays(localPositions, localNormals, localUvs, localBones, localWeights, localIndices);
            arrayMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, morphArrays);
            arrayMesh.SurfaceSetName(arrayMesh.GetSurfaceCount() - 1, SafeName(material.NameLocal, "Material"));
            arrayMesh.SurfaceSetMaterial(arrayMesh.GetSurfaceCount() - 1, BuildMaterial(document, material, absolutePath));
            indexOffset += count;
        }
        if (document.Materials.Count == 0 && document.Indices.Count > 0)
        {
            var indices = document.Indices.ToArray();
            for (var i = 0; i + 2 < indices.Length; i += 3)
                (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
            arrayMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, NewSurfaceArrays(positions, normals, uvs, bones, weights, indices), BuildMorphArrays(document, vertexMorphs, Enumerable.Range(0, positions.Length).ToArray(), scale));
        }

        var skin = new Skin();
        for (var i = 0; i < document.Bones.Count; i++)
            skin.AddNamedBind(SafeName(document.Bones[i].NameLocal, $"Bone_{i}"), new Transform3D(Basis.Identity, -ToGodot(document.Bones[i].Position, scale)));
        return new MeshInstance3D { Name = "ModelMesh", Mesh = arrayMesh, Skin = skin };
    }

    private static Godot.Collections.Array<Godot.Collections.Array> BuildMorphArrays(PmxDocument document, PmxMorph[] morphs, int[] sourceVertices, float scale)
    {
        var result = new Godot.Collections.Array<Godot.Collections.Array>();
        foreach (var morph in morphs)
        {
            var offsets = new Vector3[sourceVertices.Length];
            var vertexRemap = sourceVertices.Select((source, index) => (source, index)).ToDictionary(item => item.source, item => item.index);
            foreach (var item in morph.Offsets.OfType<PmxVertexMorphOffset>())
                if (vertexRemap.TryGetValue(item.VertexIndex, out var index))
                    offsets[index] = ToGodot(item.Offset, scale);
            var arrays = new GArray();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = offsets;
            arrays[(int)Mesh.ArrayType.Normal] = new Vector3[sourceVertices.Length];
            result.Add(arrays);
        }
        return result;
    }

    private static GArray NewSurfaceArrays(Vector3[] positions, Vector3[] normals, Vector2[] uvs, int[] bones, float[] weights, int[] indices)
    {
        var arrays = new GArray();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = positions;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Bones] = bones;
        arrays[(int)Mesh.ArrayType.Weights] = weights;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        return arrays;
    }

    private static Material BuildMaterial(PmxDocument document, PmxMaterial material, string absolutePath)
    {
        var shader = ResourceLoader.Load<Shader>("res://addons/godot_mmd/materials/mmd_toon.gdshader");
        var result = new ShaderMaterial
        {
            ResourceName = SafeName(material.NameLocal, "Material"),
            Shader = shader
        };
        result.SetShaderParameter("albedo_color", new Color(material.Diffuse.X, material.Diffuse.Y, material.Diffuse.Z, material.Diffuse.W));
        var image = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        image.Fill(Colors.White);
        Texture2D texture = ImageTexture.CreateFromImage(image);
        if (material.TextureIndex >= 0 && material.TextureIndex < document.Textures.Count)
        {
            var root = Path.GetDirectoryName(absolutePath) ?? throw new InvalidOperationException("PMX model has no parent folder.");
            var textureAbsolute = AssetPathResolver.ResolveWithinRoot(root, document.Textures[material.TextureIndex]);
            if (File.Exists(textureAbsolute))
            {
                var textureResourcePath = ProjectSettings.LocalizePath(textureAbsolute);
                texture = ResourceLoader.Load<Texture2D>(textureResourcePath);
            }
            else
            {
                GD.PushWarning($"MMD texture not found: {textureAbsolute}");
            }
        }
        result.SetShaderParameter("albedo_texture", texture);
        return result;
    }

    private static MmdPhysicsDefinition BuildPhysicsDefinition(PmxDocument document, float scale)
    {
        var definition = new MmdPhysicsDefinition();
        foreach (var body in document.RigidBodies)
        {
            definition.Bodies.Add(new GDictionary
            {
                ["name"] = body.NameLocal,
                ["bone"] = body.BoneIndex,
                ["group"] = (int)body.CollisionGroup,
                ["mask"] = (int)body.CollisionMask,
                ["shape"] = (int)body.Shape,
                ["size"] = ToGodot(body.Size, scale),
                ["position"] = ToGodot(body.Position, scale),
                ["rotation"] = ToGodotEuler(body.Rotation),
                ["mass"] = body.Mass,
                ["linear_damping"] = body.LinearDamping,
                ["angular_damping"] = body.AngularDamping,
                ["restitution"] = body.Restitution,
                ["friction"] = body.Friction,
                ["mode"] = (int)body.Mode
            });
        }
        foreach (var joint in document.Joints)
        {
            var linearLimits = PhysicsPolicy.ReflectLinearLimits(joint.LinearMinimum, joint.LinearMaximum, scale);
            var angularLimits = PhysicsPolicy.ReflectAngularLimits(joint.AngularMinimum, joint.AngularMaximum);
            definition.Joints.Add(new GDictionary
            {
                ["name"] = joint.NameLocal,
                ["body_a"] = joint.RigidBodyA,
                ["body_b"] = joint.RigidBodyB,
                ["position"] = ToGodot(joint.Position, scale),
                ["rotation"] = ToGodotEuler(joint.Rotation),
                ["linear_min"] = new Vector3(linearLimits.Minimum.X, linearLimits.Minimum.Y, linearLimits.Minimum.Z),
                ["linear_max"] = new Vector3(linearLimits.Maximum.X, linearLimits.Maximum.Y, linearLimits.Maximum.Z),
                ["angular_min"] = new Vector3(angularLimits.Minimum.X, angularLimits.Minimum.Y, angularLimits.Minimum.Z),
                ["angular_max"] = new Vector3(angularLimits.Maximum.X, angularLimits.Maximum.Y, angularLimits.Maximum.Z),
                ["linear_spring"] = new Vector3(joint.LinearSpring.X, joint.LinearSpring.Y, joint.LinearSpring.Z),
                ["angular_spring"] = new Vector3(joint.AngularSpring.X, joint.AngularSpring.Y, joint.AngularSpring.Z)
            });
        }
        return definition;
    }

    private static void AddOwned(Node parent, Node child, Node? owner = null)
    {
        parent.AddChild(child);
        child.Owner = owner ?? parent;
    }

    private static string SafeName(string value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value.Replace('/', '_').Replace(':', '_');
    private static Vector3 ToGodot(NVector3 value, float scale) => new(value.X * scale, value.Y * scale, -value.Z * scale);
    private static Vector3 ToGodotDirection(NVector3 value) => new(value.X, value.Y, -value.Z);
    private static Vector3 ToGodotEuler(NVector3 value) => new(-value.X, -value.Y, value.Z);
    private static Vector3 ToGodotLimits(NVector3 value, float scale) => new(value.X * scale, value.Y * scale, value.Z * scale);
    private static float GetComponent(System.Numerics.Vector4 value, int index) => index switch { 0 => value.X, 1 => value.Y, 2 => value.Z, _ => value.W };
}
#endif
