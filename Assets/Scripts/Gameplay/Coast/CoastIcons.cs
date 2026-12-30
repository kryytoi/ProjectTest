using System;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    internal static class CoastIcons
    {
        static readonly string[] ids=("pickaxe stone iron_ore steel_ore coal ember iron steel parts food medkit c4 dynamite cobalt furnace cupboard").Split(' ');
        static readonly Sprite[] sprites=new Sprite[17];
        public static Sprite Find(string item)
        {
            int index=item=="axe"?16:Array.IndexOf(ids,item);
            if(index<0)return null;
            if(sprites[index])return sprites[index];
            bool quarry=index==16 || index<5;
            var tex=Resources.Load<Texture2D>(quarry?"Coast/QuarryIcons":"Coast/GearAtlas");
            if(!tex)return null;
            int cols=quarry?3:4,cell=quarry?(index+1)%17:index;
            float size=(float)tex.width/cols;
            var bounds=new Rect((cell%cols)*size,(cols-1-cell/cols)*size,size,size);
            sprites[index]=Sprite.Create(tex,bounds,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            return sprites[index];
        }
    }
}
