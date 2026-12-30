using System;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    [Serializable] public sealed class IslandMapMarker
    {
        public string Id, Title;
        public Vector3 Position;
        public Color Color = Color.white;
    }
    public sealed class IslandMapData : ScriptableObject
    {
        public Texture2D MapTexture;
        public Sprite PlayerArrow, MarkerDot;
        public Vector2 Origin, Size;
        public IslandMapMarker[] Markers = new IslandMapMarker[0];
        public bool NorthIsNegativeZ;
        public Vector2 WorldToUV(Vector3 position)
        {
            Vector2 uv = new Vector2((position.x-Origin.x)/Size.x,(position.z-Origin.y)/Size.y);
            return NorthIsNegativeZ ? Vector2.one-uv : uv;
        }
        public float Bearing(float worldYaw) => Mathf.Repeat(worldYaw+(NorthIsNegativeZ ? 180f : 0f),360f);
    }
}
