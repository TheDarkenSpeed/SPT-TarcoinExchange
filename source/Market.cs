using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
namespace TarcoinExchange;

public record Rates(int RUB=10000,int USD=100,int EUR=90,int Hours=24,int Percent=15,string Language="auto"){
 public int[] Prices(long unix){
  if(Hours<1||Hours>720||Percent<0||Percent>80||new[]{RUB,USD,EUR}.Any(n=>n<1||n>10000000))
   throw new InvalidDataException("Check rates.json");
  long slot=unix/(3600L*Hours);
  var change=new Random((int)slot ^ 174053).Next(-Percent,Percent+1);
  return new[]{RUB,USD,EUR}.Select(n=>Math.Max(1,(int)Math.Round(n*(100+change)/100.0))).ToArray();
 }
}
[Injectable(InjectionType.Singleton,OnLoadOrder.TraderCallbacks+1)]
public class Market(TradersTable traders,TemplateTable templates):IOnLoad,IOnUpdate {
 public static readonly MongoId Coin=new("69dd0de23dfe95d9e70b5ebb");
 static readonly MongoId[] currencies=[ItemTpl.MONEY_ROUBLES,ItemTpl.MONEY_DOLLARS,ItemTpl.MONEY_EUROS];
 static Rates settings=new();
 public static int MaxStack {get;private set;}
 public static int[] Current {get;private set;}=[];
 public static void Apply(TraderAssort a,int[] prices){
  for(int i=0;i<3;i++){
   var id=TradeGuard.Offer(i);
   if(!a.Items.Any(x=>x.Id==id))
    a.Items.Add(new Item{Id=id,Template=Coin,ParentId="hideout",SlotId="hideout",Upd=new Upd{UnlimitedCount=true,StackObjectsCount=TradeGuard.Limit(prices[i])}});
   var stock=a.Items.First(x=>x.Id==id).Upd!;
   stock.StackObjectsCount=Math.Min(stock.StackObjectsCount??0,TradeGuard.Limit(prices[i]));
   a.LoyalLevelItems[id]=1;
   a.BarterScheme[id]=[[new BarterScheme{Template=currencies[i],Count=prices[i]}]];
  }
 }
 // Only change the selection grid. SPT delivers selected stacks by mail.
 public static int AllowPrestige(Prestige? prestige){
  int changed=0;
  foreach(var level in prestige?.Elements??[]){
   var filters=level?.TransferConfigs?.StashConfig?.Filters;
   // An empty allowlist can mean unrestricted. Never narrow it.
   if(filters?.IncludedItems is not {Count:>0} allowed || allowed.Contains(Coin))continue;
   if(filters.ExcludedItems?.Contains(Coin)==true)continue;
   allowed.Add(Coin);
   changed++;
  }
  return changed;
 }
 public Task OnLoadAsync(CancellationToken token){
  if(!templates.Items.TryGetValue(Coin,out var item)) {Console.WriteLine("[TC] Missing TarCoin template");return Task.CompletedTask;}
  try{
   var path=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Market).Assembly.Location)!,"rates.json");
   settings=JsonSerializer.Deserialize<Rates>(File.ReadAllText(path))??throw new InvalidDataException();
   settings.Prices(0);
   Language.Configure(settings.Language);
  }catch(Exception){Console.WriteLine("[TC] Bad rates.json. Exchange disabled.");return Task.CompletedTask;}
  item.Properties.StackMaxSize=100000; MaxStack=100000;
  foreach(var tpl in new[]{ItemTpl.CONTAINER_MONEY_CASE,ItemTpl.CONTAINER_SIMPLE_WALLET,ItemTpl.CONTAINER_WZ_WALLET,ItemTpl.CONTAINER_LOUI_PEETON_DELUXE_WALLET}){
   if(!templates.Items.TryGetValue(tpl,out var container))continue;
   foreach(var grid in container.Properties.Grids??[])
    foreach(var filter in grid.Properties?.Filters??[]){
     if(filter.Filter is {Count:>0})filter.Filter.Add(Coin);
     filter.ExcludedFilter?.Remove(Coin);
    }
  }
  Console.WriteLine($"[TC] Prestige filters updated: {AllowPrestige(templates.Prestige)}");
  Refresh();
  return Task.CompletedTask;
 }
 void Refresh(){
  var prices=settings.Prices(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
  if(prices.SequenceEqual(Current))return;
  Apply(traders[Traders.MECHANIC].Assort,prices);
  Current=prices;
  Console.WriteLine("[TC] Mechanic RUB/USD/EUR "+string.Join("/",prices));
 }
 public Task<bool> OnUpdateAsync(long elapsed,CancellationToken token){
  if(elapsed<15||MaxStack==0)return Task.FromResult(false);
  Refresh();return Task.FromResult(true);
 }
}
