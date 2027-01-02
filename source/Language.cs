using System.Collections.Concurrent;
using SPTarkov.Server.Core.Models.Common;
namespace TarcoinExchange;

public static class Language {
 static readonly ConcurrentDictionary<MongoId,string> detected=new();
 static readonly ConcurrentDictionary<MongoId,string> manual=new();
 static string configured="auto";
 public static void Configure(string? value){
  configured=value?.Trim().ToLowerInvariant() switch {"en"=>"en","ru"=>"ru",_=>"auto"};
 }
 public static void Observe(string url,MongoId id){
  if(id.IsEmpty || string.IsNullOrEmpty(url))return;
  var path=url.Split('?','#')[0].TrimEnd('/');
  var code=path.Split('/').Last().Split('-','_')[0];
  if(code.Length==0)return;
  var lang=code.Equals("ru",StringComparison.OrdinalIgnoreCase)?"ru":"en";
  // The global locale used by the game takes precedence over startup menu requests.
  if(path.Contains("/menu/locale/"))detected.TryAdd(id,lang);
  else detected[id]=lang;
 }
 public static bool Russian(MongoId id){
  if(manual.TryGetValue(id,out var choice))return choice=="ru";
  if(configured!="auto")return configured=="ru";
  return detected.TryGetValue(id,out var lang)&&lang=="ru";
 }
 public static void Select(MongoId id,string? command){
  var parts=(command??"").Trim().ToLowerInvariant().Split(' ',StringSplitOptions.RemoveEmptyEntries);
  if(parts is not ["spt","tc",var option])return;
  if(option=="auto")manual.TryRemove(id,out _);
  else if(option is "en" or "ru")manual[id]=option;
 }
 public static string Help=>configured switch{
  "ru"=>"spt tc — баланс и курс у Механика. spt tc en | ru | auto",
  "en"=>"spt tc — balance and Mechanic's rates. spt tc en | ru | auto",
  _=>"spt tc — balance and rates / баланс и курс. spt tc en | ru | auto"
 };
 public static string Raid(MongoId id)=>Russian(id)?
  "TarCoin нельзя брать в рейд. Переложи монеты и контейнеры с ними в схрон.":
  "You cannot take TarCoins into a raid. Move the coins and any containers holding them to your stash.";
 public static string Refresh(MongoId id)=>Russian(id)?
  "Баланс TC изменился. Для обновления схрона перемести другой предмет, например бинт.":
  "Your TC balance has changed. Move an unrelated item, such as a bandage, to refresh your stash.";
 public static string Status(MongoId id,int balance,int gear,int pending,int[] prices){
  bool ru=Russian(id);
  var rates=prices.Length==3?$"{prices[0]} RUB / {prices[1]} USD / {prices[2]} EUR":(ru?"недоступен":"unavailable");
  return (ru?
   $"Схрон и магазин: {balance} TC\nВ экипировке: {gear} TC\nЖдут места в схроне: {pending} TC\nМеханик, 1 TC: {rates}\nЕсли остаток устарел, перемести другой предмет в схроне.":
   $"Stash and shop balance: {balance} TC\nIn gear: {gear} TC\nWaiting for stash space: {pending} TC\nMechanic, 1 TC: {rates}\nIf the count looks outdated, move an unrelated item in your stash.")+
   "\nspt tc en | spt tc ru | spt tc auto";
 }
}
