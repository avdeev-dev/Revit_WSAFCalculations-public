using System;
using System.Collections.Generic;
using System.Linq;
using WFAS.Calculations.Norms;
namespace WFAS.Calculations {
 public static class DemandNetwork {
  static bool Positive(double x)=>x>0&&!double.IsInfinity(x);
  public static double Alpha(int n,double probability){
   if(n<1||!Positive(probability)||probability>1)throw new ArgumentException("Недопустимые N/P");
   if(n==1)throw new ArgumentException("Для одного прибора используйте А.1");
   if(probability>0.1&&n<=200){if(probability>0.8)throw new ArgumentException("За пределами Б.1");}
   else if(n*probability<Sp30.B2[0,0]||n*probability>Sp30.B2[Sp30.B2.GetLength(0)-1,0])throw new ArgumentException("За пределами Б.2");
   return Sp30.Alpha(n,probability);
  }
  public static double Water(int n,double p,double q0,double maxFixture){
   if(!Positive(q0)||!Positive(maxFixture)||n<1||!Positive(p)||p>1)throw new ArgumentException("Проверьте исходные данные");
   return n==1?maxFixture:Math.Max(maxFixture,5*q0*Alpha(n,p));
  }
  public static double Hour(int n,double p,double q0,double q0hr){
   if(!Positive(q0hr)||!Positive(q0)||!Positive(p)||p>1||n<1)throw new ArgumentException("Проверьте часовые данные");
   double ph=Sp30.Phr(p,q0,q0hr); if(!Positive(ph)||ph>1)throw new ArgumentException("Phr вне диапазона");
   if(n==1)throw new ArgumentException("Для одного прибора задайте часовой расход отдельно");
   return 0.005*q0hr*Alpha(n,ph);
  }
  public sealed class Tree {public Dictionary<long,long> Parent=new Dictionary<long,long>();public List<long> Order=new List<long>();}
  public static Tree Orient(Dictionary<long,HashSet<long>> graph,long root){
   if(!graph.ContainsKey(root))throw new ArgumentException("Нет корня");
   var t=new Tree();t.Parent.Add(root,root);t.Order.Add(root);
   for(int i=0;i<t.Order.Count;i++){long a=t.Order[i];foreach(long b in graph[a]){
    if(a==b||!graph.ContainsKey(b)||!graph[b].Contains(a))throw new ArgumentException("Некорректное ребро");
    if(b==t.Parent[a])continue;
    if(t.Parent.ContainsKey(b))throw new ArgumentException("Кольцо или неоднозначная топология");
    t.Parent.Add(b,a);t.Order.Add(b);
   }}if(t.Order.Count!=graph.Count)throw new ArgumentException("Несвязная сеть");return t;
  }
  public sealed class Load {public int N;public int U;public double Max;}
  public static Dictionary<long,Load> AggregateMixed(Tree t,Dictionary<long,double> fixtures,Dictionary<long,Load> virtualLoads){
   var result=t.Order.ToDictionary(k=>k,k=>new Load());
   foreach(var f in fixtures){if(!result.ContainsKey(f.Key)||!Positive(f.Value))throw new ArgumentException("Некорректный прибор");result[f.Key].N=1;result[f.Key].Max=f.Value;}
   foreach(var f in virtualLoads){var v=f.Value;if(!result.ContainsKey(f.Key)||fixtures.ContainsKey(f.Key)||v==null||v.N<1||v.U<0||!Positive(v.Max))throw new ArgumentException("Некорректная или двойная виртуальная нагрузка");result[f.Key]=new Load{N=v.N,U=v.U,Max=v.Max};}
   for(int i=t.Order.Count-1;i>0;i--){var a=result[t.Order[i]];var b=result[t.Parent[t.Order[i]]];b.N=checked(b.N+a.N);b.U=checked(b.U+a.U);b.Max=Math.Max(b.Max,a.Max);}return result;
  }
  public static Dictionary<long,Load> Aggregate(Tree t,Dictionary<long,double> fixtures){
   if(fixtures.Keys.Any(k=>!t.Parent.ContainsKey(k))||fixtures.Values.Any(v=>!Positive(v)))throw new ArgumentException("Некорректный прибор");
   var result=t.Order.ToDictionary(k=>k,k=>new Load());
   foreach(var f in fixtures){result[f.Key].N=1;result[f.Key].Max=f.Value;}
   for(int i=t.Order.Count-1;i>0;i--){var a=result[t.Order[i]];var b=result[t.Parent[t.Order[i]]];b.N=checked(b.N+a.N);b.Max=Math.Max(b.Max,a.Max);}
   return result;
  }
 }
}
