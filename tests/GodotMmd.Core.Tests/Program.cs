namespace GodotMmd.Core.Tests;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args is ["--dump-physics", var dumpModel])
        {
            using var input = File.OpenRead(dumpModel);
            var pmx = GodotMmd.Core.Pmx.PmxReader.Read(input);
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { pmx.RigidBodies, pmx.Joints }, new System.Text.Json.JsonSerializerOptions { IncludeFields = true }));
            return 0;
        }
        if (args is ["--inspect-physics", var inspectModel])
        {
            using var input = File.OpenRead(inspectModel);
            var pmx = GodotMmd.Core.Pmx.PmxReader.Read(input);
            foreach (var index in new[] {0,1,117,162,330})
            {
                var body = pmx.RigidBodies[index];
                Console.WriteLine($"BODY {index} {body.NameLocal} mode={body.Mode} mass={body.Mass} bone={body.BoneIndex} pos={body.Position} size={body.Size} rotation={body.Rotation} damping={body.LinearDamping},{body.AngularDamping} group={body.CollisionGroup} mask={body.CollisionMask:X4} joints={pmx.Joints.Count(j=>j.RigidBodyA==index||j.RigidBodyB==index)}");
                foreach(var joint in pmx.Joints.Where(j=>j.RigidBodyA==index||j.RigidBodyB==index))
                    Console.WriteLine($"JOINT {joint.NameLocal} pair={joint.RigidBodyA},{joint.RigidBodyB} pos={joint.Position} lin={joint.LinearMinimum}..{joint.LinearMaximum} ang={joint.AngularMinimum}..{joint.AngularMaximum} k={joint.LinearSpring}/{joint.AngularSpring}");
            }
            foreach(var group in pmx.RigidBodies.GroupBy(b=>b.Mode)) Console.WriteLine($"MODE {group.Key} count={group.Count()} mass_min={group.Min(b=>b.Mass)}");
            var graph = Enumerable.Range(0, pmx.RigidBodies.Count).Select(_=>new List<int>()).ToArray();
            foreach(var joint in pmx.Joints)
            {
                if(joint.RigidBodyA<0||joint.RigidBodyB<0||joint.RigidBodyA>=graph.Length||joint.RigidBodyB>=graph.Length) continue;
                graph[joint.RigidBodyA].Add(joint.RigidBodyB);
                graph[joint.RigidBodyB].Add(joint.RigidBodyA);
            }
            var visited = new HashSet<int>();
            foreach(var start in Enumerable.Range(0, graph.Length))
            {
                if(!visited.Add(start)) continue;
                var component = new List<int>();
                var pending = new Queue<int>(); pending.Enqueue(start);
                while(pending.TryDequeue(out var current)) { component.Add(current); foreach(var next in graph[current]) if(visited.Add(next)) pending.Enqueue(next); }
                Console.WriteLine($"COMPONENT bodies={component.Count} first={start}:{pmx.RigidBodies[start].NameLocal} follow={component.Count(i=>pmx.RigidBodies[i].Mode==GodotMmd.Core.Pmx.PmxRigidBodyMode.FollowBone)} translation_anchors={string.Join(';',component.Where(i=>pmx.RigidBodies[i].Mode==GodotMmd.Core.Pmx.PmxRigidBodyMode.DynamicWithBoneTranslation).Select(i=>$"{i}:{pmx.RigidBodies[i].NameLocal}"))}");
            }
            Console.WriteLine($"SPRINGS linear_max={pmx.Joints.Max(j=>j.LinearSpring.Length())} angular_max={pmx.Joints.Max(j=>j.AngularSpring.Length())}");
            foreach(var joint in pmx.Joints.Where(j=>j.NameLocal.StartsWith("Tail")||j.AngularSpring.Length()>100))
                Console.WriteLine($"TAIL_OR_SPRING {joint.NameLocal} pair={joint.RigidBodyA},{joint.RigidBodyB} lin={joint.LinearMinimum}..{joint.LinearMaximum} ang={joint.AngularMinimum}..{joint.AngularMaximum} spring={joint.LinearSpring}/{joint.AngularSpring}");
            foreach(var joint in pmx.Joints.Where(j=>j.AngularSpring.Length()>0 && j.AngularMinimum!=j.AngularMaximum).Take(10))
                Console.WriteLine($"ACTIVE_ANGULAR_SPRING {joint.NameLocal} pair={joint.RigidBodyA},{joint.RigidBodyB} spring={joint.AngularSpring}");
            return 0;
        }
        if (args is ["--evaluate-assets", var evaluateModel, var evaluateMotion])
        {
            using var modelStream = File.OpenRead(evaluateModel);
            using var motionStream = File.OpenRead(evaluateMotion);
            var pmx = GodotMmd.Core.Pmx.PmxReader.Read(modelStream);
            var vmd = GodotMmd.Core.Vmd.VmdReader.Read(motionStream);
            var sampler = new GodotMmd.Core.Animation.VmdSampler(vmd);
            var solver = new GodotMmd.Core.Animation.PmxPoseSolver(pmx.Bones);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var maxRadius = 0f;
            for (var frame = 0; frame <= 464; frame++)
            {
                solver.Evaluate(sampler, frame / 30.0);
                if (solver.GlobalPositions.Any(v => !float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z)))
                    throw new InvalidOperationException($"Non-finite pose at {frame}");
                maxRadius = Math.Max(maxRadius, solver.GlobalPositions.Max(v => v.Length()));
                if (frame % 90 == 0)
                {
                    var head = pmx.Bones.FindIndex(b => b.NameLocal == "頭");
                    Console.WriteLine($"POSE frame={frame} head={solver.GlobalPositions[head]} radius={maxRadius:F2}");
                }
            }
            var activeMissing = vmd.BoneFrames.Where(pair => !pmx.Bones.Any(b=>b.NameLocal==pair.Key) && pair.Value.Any(f=>f.Translation.LengthSquared()>1e-5f || Math.Abs(f.Rotation.W)<0.9999)).Select(pair=>pair.Key).ToArray();
            Console.WriteLine($"POSE_EVALUATION_OK frames=465 ms_per_frame={watch.Elapsed.TotalMilliseconds/465:F2} radius={maxRadius:F2} active_missing={string.Join(",",activeMissing)}");
            return 0;
        }
        if (args is ["--inspect-assets", var modelPath, var motionPath])
        {
            using var pmxStream = File.OpenRead(modelPath);
            using var vmdStream = File.OpenRead(motionPath);
            var pmx = GodotMmd.Core.Pmx.PmxReader.Read(pmxStream);
            var vmd = GodotMmd.Core.Vmd.VmdReader.Read(vmdStream);
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new
            {
                Model = pmx.NameLocal,
                Vertices = pmx.Vertices.Count,
                Materials = pmx.Materials.Select(m => new { m.NameLocal, m.IndexCount, m.Diffuse.W, Texture = m.TextureIndex >= 0 ? pmx.Textures[m.TextureIndex] : "" }),
                Bones = pmx.Bones.Select((b, i) => new { Index = i, b.NameLocal, b.ParentIndex, Flags = b.Flags.ToString(), b.InheritParentIndex, b.InheritWeight, Ik = b.Ik }),
                Morphs = pmx.Morphs.Select(m => new { m.NameLocal, Kind = m.Kind.ToString(), Count = m.Offsets.Count }),
                Bodies = pmx.RigidBodies.Count,
                Joints = pmx.Joints.Count,
                Bounds = new { Min = new[] {pmx.Vertices.Min(v=>v.Position.X),pmx.Vertices.Min(v=>v.Position.Y),pmx.Vertices.Min(v=>v.Position.Z)}, Max = new[] {pmx.Vertices.Max(v=>v.Position.X),pmx.Vertices.Max(v=>v.Position.Y),pmx.Vertices.Max(v=>v.Position.Z)} },
                MotionBones = vmd.BoneFrames.Keys,
                MissingMotionBones = vmd.BoneFrames.Keys.Except(pmx.Bones.Select(b => b.NameLocal)),
                MotionMorphs = vmd.MorphFrames.Keys,
                CameraFrames = vmd.CameraFrames.Count,
                LastFrame = vmd.BoneFrames.Values.SelectMany(f => f).Max(f => f.Frame)
            }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        if (args is ["--write-smoke-fixtures", var outputDirectory])
        {
            Directory.CreateDirectory(outputDirectory);
            WriteFixture(PmxFixture.BasicScene(), Path.Combine(outputDirectory, "basic_import.pmx"));
            WriteFixture(VmdFixture.ModelMotion(), Path.Combine(outputDirectory, "model_motion_import.vmd"));
            WriteFixture(VmdFixture.SingleCamera(), Path.Combine(outputDirectory, "camera_motion_import.vmd"));
            Console.WriteLine($"FIXTURES_WRITTEN {outputDirectory}");
            return 0;
        }

        var tests = new (string Name, Action Body)[]
        {
            ("PMX header is parsed", PmxReaderTests.ReadsMinimalHeader),
            ("PMX pose keeps rest offsets and forward parents", PoseSolverTests.PreservesRestOffsetsAndForwardParents),
            ("PMX pose inherits auxiliary rotation", PoseSolverTests.InheritsAuxiliaryRotation),
            ("PMX IK reaches its goal", PoseSolverTests.ReachesIkGoal),
            ("PMX deform payloads keep binary alignment", PmxReaderTests.ReadsEveryDeformMode),
            ("PMX scene sections are parsed", PmxReaderTests.ReadsSceneSections),
            ("VMD camera is parsed", VmdReaderTests.ReadsCamera),
            ("VMD model motion and IK are parsed", VmdReaderTests.ReadsModelMotion),
            ("VMD model motion is sampled at 30 FPS", VmdReaderTests.SamplesModelMotion),
            ("Bezier endpoints are stable", BezierTests.Endpoints),
            ("Audio clock never moves backward", ClockTests.IsMonotonic),
            ("Clock supports pause, speed, seek and stop", ClockTests.SupportsPauseSpeedSeekAndStop),
            ("Clock wraps duration and reports discontinuity", ClockTests.WrapsAtDurationAndReportsDiscontinuity),
            ("Physics policy converts PMX collision groups and body modes", PhysicsPolicyTests.ConvertsPmxGroupsAndModes),
            ("Physics constraints keep ordered reflected limits", PhysicsPolicyTests.ReflectsConstraintIntervals),
            ("PMX texture paths stay inside the model folder", PmxReaderTests.RejectsEscapingTexturePath)
        };

        var failures = 0;
        foreach (var (name, body) in tests)
        {
            try
            {
                body();
                Console.WriteLine($"PASS {name}");
            }
            catch (Exception exception)
            {
                failures++;
                Console.Error.WriteLine($"FAIL {name}: {exception.Message}");
            }
        }

        Console.WriteLine($"RESULT {tests.Length - failures}/{tests.Length} passed");
        return failures == 0 ? 0 : 1;
    }

    private static void WriteFixture(MemoryStream source, string path)
    {
        using (source)
        using (var destination = File.Create(path))
            source.CopyTo(destination);
    }
}
