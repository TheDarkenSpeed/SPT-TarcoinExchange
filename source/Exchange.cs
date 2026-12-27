using SPTarkov.Server.Core.Models.Eft.Ws;
using SPTarkov.Server.Core.Models.Eft.Game;
using Path = System.IO.Path;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Dialogue.Commando.SptCommands;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Dialog;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services;
using SPTarkov.Server.Core.Services.Commerce;
using Range = SemanticVersioning.Range;
using Version = SemanticVersioning.Version;

namespace TarcoinExchange;
public record Metadata : IModMetadata {
 public string ModGuid {get;init;}="local.dima.tarcoinexchange";
 public string Name {get;init;}="TarcoinExchangeMain";
 public string Author {get;init;}="Dima";
 public Version Version {get;init;}=new("2.1.1");
 public Range SptVersion {get;init;}=new("~5.0.0");
 public bool HasPrepatcher {get;init;}
 public List<string>? Contributors {get;init;}
 public List<string>? Incompatibilities {get;init;}
 public Dictionary<string,Range>? ModDependencies {get;init;}
 public string? Url {get;init;}
 public string License {get;init;}="MIT";
}

[Injectable]
public class Exchange(SaveServer saves, MailSendService mail) : ISptCommand {
 public string Command=>"tc";
 public string CommandHelp=>"spt tc — физические TC и курс у Механика";
 public ValueTask<string> PerformAction(UserDialogInfo bot,MongoId id,SendMessageRequest req){
  var p=saves.GetProfile(id).CharacterData?.PmcData;
  var inv=p?.Inventory;
  mail.SendUserMessageToPlayer(id,bot,$"Схрон и магазин: {Wallet.Balance(inv)} TC. В экипировке: {Wallet.In(inv,inv?.Equipment).Sum(Wallet.Count)}. Ждут места в схроне: {p?.TarCoinBalance??0}. RUB/USD/EUR: {string.Join("/",Market.Current)}. Для обновления перемести обычный предмет в схроне.");
  return new(req.DialogId);
 }
}
