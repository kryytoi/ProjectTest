using System;
using UnityEngine;
namespace ProjectTest.Menu{
 [Serializable] public sealed class WinterBook{
    public int snow,owned,back=-1,cap=-1,suit=-1,rolls;
    public int[] goals=new int[3],claims=new int[3],mail=new int[5];
    public static readonly int[] quotas={3,4,1},pay={10,15,40},chance={13,12,6,3,3,20,6,10,14,13},cosmetic={0,1,2,15,16};
    public static readonly string[] tasks={"Добудь дерево или руду","Победи заражённых","Победи босса"};
    public static readonly string[] products={"Полярный колпак","Посылка","Механические ходули","Венок","Бубенцы","Горные лыжи","Ледяная звезда","Леденец","Снеговик","Оленьи рожки","Маяк","Барабан","Крылья метели","Снежный шар","Еловая ветка","Красная смена","Голубой лёд","Северный лес","Полярная ночь"};
    public static readonly string[] detail={"Меховая опушка и мягкий помпон","Плотная упаковка с золотой лентой","Сложенные опоры с парными шарнирами","Хвоя с ягодами и звездой","Пара латунных колокольчиков","Горный комплект с креплениями","Шесть лучей прозрачного льда","Зимняя мятная трость","Морковка и высокий цилиндр","Ветвистый обод с ягодами","Лампа смотрителя перевала","Парадный барабан с натяжками","Белые перья и янтарная звезда","Сувенир со станции","Маленькая ёлка в огнях","Красно-белый комплект Project Test","Голубая вязка со снежинками","Еловый трикотаж с золотыми ромбами","Сливовый узор северного сияния"};
    public static readonly string[] prizes={"Колпак","Посылка","Мех. ходули","Красная смена","Голубой лёд","5 снежинок","ППШ","Кожаный шлем","Аптечка","9 мм ×30"};
    public static readonly string[] cargo={"ppsh41","leather_helmet","medkit","ammo9"};
    public static bool Testing;
    static string Key=>Testing?"ProjectTest.Review.Season1":"ProjectTest.Winter1";
    static string loaded;
    static WinterBook cache;
    public static WinterBook Current{
        get{if(loaded!=Key || cache==null){
            loaded=Key;cache=JsonUtility.FromJson<WinterBook>(PlayerPrefs.GetString(Key,""))??new WinterBook();
        }return cache;}
    }
    public void Save(){PlayerPrefs.SetString(Key,JsonUtility.ToJson(this));PlayerPrefs.Save();}
    public bool Has(int i)=>i>=0 && i<products.Length && (owned&(1<<i))!=0;
    public bool Worn(int i)=>i==cap||i==back||i==suit;
    public static int Cost(int i)=>i>=15?65:i==2||i==12||i==13?45:i%3==0?25:15;
    public bool Buy(int i){
        if(i<0||i>=19||Has(i)||snow<Cost(i))return false;
        snow-=Cost(i);owned|=1<<i;Save();return true;
    }
    public void Wear(int i){
        if(!Has(i))return;
        int value=Worn(i)?-1:i;
        if(i>=15)suit=value;else if(i==0||i==9)cap=value;else back=value;
        Save();
    }
    public static void Progress(int i){var d=Current;d.goals[i]++;d.Save();}
    public bool Claim(int i){
        if(goals[i]<quotas[i])return false;
        goals[i]-=quotas[i];claims[i]++;snow+=pay[i];Save();return true;
    }
    public static int Prize(int ticket){
        for(int i=0;i<10;i++){ticket-=chance[i];if(ticket<0)return i;}
        throw new ArgumentOutOfRangeException();
    }
    public int Spin(){
        if(snow<10)return -1;
        int k=Prize(UnityEngine.Random.Range(0,100));snow-=10;rolls++;
        if(k<5){if(Has(cosmetic[k]))snow+=5;else owned|=1<<cosmetic[k];}
        else if(k==5)snow+=5;
        else mail[k-6]++;
        Save();return k;
    }
 }
}
