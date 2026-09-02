using Godot;

public sealed class PaintSkin
{
	private readonly Vector3[] _rest;
	private readonly int[] _bones;
	private readonly float[] _weights;
	private readonly Skeleton3D _skeleton;
	private readonly Skin _skin;
	private readonly Transform3D[] _bind;
	private readonly int[] _boneOf;
	private readonly Transform3D[] _matrices;
	private readonly Vector3[] _posed;

	public PaintSkin(Vector3[] rest, int[] bones, float[] weights, Skeleton3D skeleton, Skin skin)
	{
		_rest = rest;
		_bones = bones;
		_weights = weights;
		_skeleton = skeleton;
		_skin = skin;
		_posed = new Vector3[rest.Length];

		int count = 0;

		if (GodotObject.IsInstanceValid(skeleton))
		{
			count = skin != null && skin.GetBindCount() > 0 ? skin.GetBindCount() : skeleton.GetBoneCount();
		}

		_bind = new Transform3D[count];
		_boneOf = new int[count];
		_matrices = new Transform3D[count];

		for (int i = 0; i < count; i++)
		{
			if (skin != null && skin.GetBindCount() > 0)
			{
				int bone = skin.GetBindBone(i);

				if (bone < 0)
				{
					StringName name = skin.GetBindName(i);
					bone = name != null ? skeleton.FindBone(name) : -1;
					_named++;
				}

				_boneOf[i] = bone;
				_bind[i] = skin.GetBindPose(i);
			}
			else
			{
				_boneOf[i] = i;
				_bind[i] = skeleton.GetBoneGlobalRest(i).AffineInverse();
			}

			if (_boneOf[i] < 0)
			{
				_unresolved++;
			}
		}
	}

	private int _named;
	private int _unresolved;

	public bool Usable => _matrices.Length > 0
		&& GodotObject.IsInstanceValid(_skeleton)
		&& _bones.Length == _rest.Length * 4
		&& _weights.Length == _rest.Length * 4;

	public string Describe()
	{
		string source = _skin != null && _skin.GetBindCount() > 0 ? "Skin" : "skeleton rest";
		return $"{source}, binds {_matrices.Length}, resolved by name {_named}, "
			+ $"unresolved {_unresolved}, usable {Usable}";
	}

	public Vector3[] Pose()
	{
		if (!Usable)
		{
			return _rest;
		}

		int boneCount = _skeleton.GetBoneCount();

		for (int i = 0; i < _matrices.Length; i++)
		{
			int bone = _boneOf[i];
			_matrices[i] = bone >= 0 && bone < boneCount
				? _skeleton.GetBoneGlobalPose(bone) * _bind[i]
				: Transform3D.Identity;
		}

		for (int v = 0; v < _rest.Length; v++)
		{
			Vector3 sum = Vector3.Zero;
			float total = 0f;

			for (int j = 0; j < 4; j++)
			{
				float weight = _weights[v * 4 + j];
				if (weight <= 0f)
				{
					continue;
				}

				int bind = _bones[v * 4 + j];
				if (bind < 0 || bind >= _matrices.Length)
				{
					continue;
				}

				sum += _matrices[bind] * _rest[v] * weight;
				total += weight;
			}

			_posed[v] = total > 0f ? sum / total : _rest[v];
		}

		return _posed;
	}
}
