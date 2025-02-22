using SharpNeedle.HedgehogEngine.Mirage;

var gensModel = ResourceUtility.Open<Model>(args[0], false);
var unleashedModel = ResourceUtility.Open<Model>(args[1], false);
var mouthModel = ResourceUtility.Open<Model>(args[2], false);

for (int i = 0; i < unleashedModel.Nodes.Count; i++)
{
    ref var node = ref CollectionsMarshal.AsSpan(unleashedModel.Nodes)[i];
    node.Name = node.Name.Replace("afaggot", "awesome");
}

var nodeMapping = gensModel.Nodes.Select(x => 
    unleashedModel.Nodes.FindIndex(y => x.Name == y.Name.Replace("_LT", string.Empty))).ToArray();

foreach (var meshGroup in gensModel.Groups)
{
    meshGroup.RemoveAll(x => x.Material.Name.Contains("mouth") || x.BoneIndices.Any(y => 
        gensModel.Nodes[y].Name.Contains("mouth", StringComparison.OrdinalIgnoreCase) ||
        gensModel.Nodes[y].Name.Contains("jaw", StringComparison.OrdinalIgnoreCase) ||
        gensModel.Nodes[y].Name.Contains("teeth", StringComparison.OrdinalIgnoreCase) ||
        gensModel.Nodes[y].Name.Contains("lip", StringComparison.OrdinalIgnoreCase)));

    foreach (var mesh in meshGroup)
    {
        bool eyelidMesh = mesh.BoneIndices.Any(x => gensModel.Nodes[x].Name.Contains("eyelid", StringComparison.OrdinalIgnoreCase));
        if (eyelidMesh)
        {
            for (uint i = 0; i < mesh.VertexCount; i++)
            {
                ref var position = ref Unsafe.As<byte, Vector3>(ref mesh.Vertices[i * mesh.VertexSize]);
                position.Y -= 0.00526991f;
                position.Z -= 0.1043101f;
            }
        }

        mesh.BoneIndices = mesh.BoneIndices.Select(x => (byte)(nodeMapping[x] == -1 ? 0 : nodeMapping[x])).ToArray();
    }
}

nodeMapping = mouthModel.Nodes.Select(x =>
    unleashedModel.Nodes.FindIndex(y => 
    {
        if (x.Name == "MouthPosition")
            return y.Name == "MouthReference";

        return x.Name == y.Name;
    })).ToArray();

for (int i = 0; i < nodeMapping.Length; i++)
{
    if (nodeMapping[i] == -1)
    {
        Console.WriteLine(mouthModel.Nodes[i].Name);    
    }
}

foreach (var meshGroup in mouthModel.Groups)
{
    foreach (var mesh in meshGroup)
    {
        mesh.BoneIndices = mesh.BoneIndices.Select(x => (byte)nodeMapping[x]).ToArray();
    }

    gensModel.Groups.Add(meshGroup);
}

foreach (var meshGroup in mouthModel.Groups)
{
    var newMeshGroup = new MeshGroup();

    foreach (var mesh in meshGroup)
    {
        var newMesh = mesh.Clone();

        var newVertices = (byte[])newMesh.Vertices.Clone();

        for (int i = 0; i < mesh.VertexCount; i++)
        {
            ref var position = ref Unsafe.As<byte, float>(ref newVertices[i * mesh.VertexSize]);
            position *= -1.0f;

            ref var normal = ref Unsafe.As<byte, uint>(ref newVertices[i * mesh.VertexSize + 16]);
            normal = (~normal & 0x3FFu) | (normal & ~0x3FFu);
        }
        newMesh.Vertices = newVertices;

        var newFaces = (ushort[])mesh.Faces.Clone();

        for (int i = 0; i < mesh.Faces.Length; i += 3)
        {
            newFaces[i + 1] = mesh.Faces[i + 2];
            newFaces[i + 2] = mesh.Faces[i + 1];
        }
        newMesh.Faces = newFaces;

        var newBoneIndices = (byte[])mesh.BoneIndices.Clone();

        for (int i = 0; i < mesh.BoneIndices.Length; i++)
        {
            int index = mesh.BoneIndices[i];
            switch (unleashedModel.Nodes[index].Name)
            {
                case "MouthReference":
                    newBoneIndices[i] = (byte)unleashedModel.Nodes.FindIndex(x => x.Name == "MouthReference_L");
                    Console.WriteLine(newBoneIndices[i]);
                    break;

                default:
                    int boneIndex = unleashedModel.Nodes.FindIndex(x => x.Name == unleashedModel.Nodes[index].Name + "1");
                    if (boneIndex == -1)
                        Console.WriteLine("wrong!!! {0}", unleashedModel.Nodes[index].Name);
                    else
                    {
                        Console.WriteLine("right!!! {0}", unleashedModel.Nodes[index].Name);
                        newBoneIndices[i] = (byte)boneIndex;
                    }
                    break;
            }
        }

        newMesh.BoneIndices = newBoneIndices;

        newMeshGroup.Add(newMesh);
    }

    gensModel.Groups.Add(newMeshGroup);
}

gensModel.Groups.RemoveAll(x => x.Count == 0);

gensModel.Nodes = unleashedModel.Nodes;
gensModel.Write(args[3], true, false);