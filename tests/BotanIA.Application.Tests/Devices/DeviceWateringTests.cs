using System.Text.Json;
using BotanIA.Application.Devices;

namespace BotanIA.Application.Tests.Devices;
public sealed class DeviceWateringTests
{
    private static readonly DateTimeOffset Now=DateTimeOffset.Parse("2026-11-24T15:00:00Z");
    private static DeviceDto Device() {
        var settings=new DeviceSettings(7,3,20,20,70,0,1,true,60,["Menta","2","3","4"],[true,false,false,false],new(false,true,true,0,30,75,2000,60000,true));
        return new(Guid.NewGuid(),"esp32-botania-01","Equipo",null,null,Guid.NewGuid(),null,null,"online",Now,-60,[],
            new(Guid.NewGuid(),settings,Now,Now,[],80,10,false,false,"",false,new(true,true,"idle","idle",false,0,0)),[new(0,Guid.NewGuid(),"Menta")]);
    }
    private static DeviceWateringRequest Configuration(DeviceDto d)=>new(d.State!.BootId,7,3,false,true,0,30,75,2000,60000);
    private static DeviceWateringCommand Command(DeviceDto d,int? duration=2000)=>new(d.State!.BootId,7,3,duration);
    [Fact] public void ConfigurationChangesOnlySoilAndWateringAndRequiresAnAssignedPlant() {
        var d=Device();var p=DeviceWateringProtocol.Configuration(d,Configuration(d),Now);
        Assert.Equal(new[]{"automatic","armed","profile"},p.EnumerateObject().Select(x=>x.Name));
        Assert.Equal(7,p.GetProperty("profile").EnumerateObject().Count());
        Assert.False(p.GetProperty("profile").TryGetProperty("tempMin",out _));
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Configuration(d with {Assignments=[]},Configuration(d),Now));
        Assert.False(DeviceWateringProtocol.Configuration(d with {Assignments=[]},Configuration(d) with {Armed=false},Now).GetProperty("profile").GetProperty("configured").GetBoolean());
    }
    [Fact] public void UnsafeModesAndUncalibratedTanksCannotBeEnabled() {
        var d=Device();
        var noTank=d with {State=d.State! with {Settings=d.State.Settings with {Watering=d.State.Settings.Watering! with {TankCalibrated=false}}}};
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Configuration(noTank,Configuration(d),Now));
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Configuration(d,Configuration(d) with {RestMs=9999},Now));
        Assert.Equal(10000,DeviceWateringProtocol.Configuration(d,Configuration(d) with {RestMs=10000},Now).GetProperty("profile").GetProperty("restMs").GetInt32());
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Configuration(d,Configuration(d) with {PulseMs=10001},Now));
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Configuration(d,Configuration(d) with {SoilMax=33},Now));
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Configuration(d,Configuration(d) with {PumpPlant=4},Now));
    }
    [Fact] public void StartAndRetryHaveDifferentContractsAndStopDoesNotRequireAnArmedPump() {
        var d=Device();DeviceWateringProtocol.Command(d,"start",Command(d),Now);
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Command(d,"start",Command(d,null),Now));
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Command(d,"retry",Command(d,null),Now));
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Command(d,"stop",Command(d),Now));
        var retry=d with {State=d.State! with {Watering=d.State.Watering! with {Status="blocked",RetryAvailable=true,RetryDurationMs=1300}}};
        DeviceWateringProtocol.Command(retry,"retry",Command(d,null),Now);
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Command(retry,"retry",Command(d,2000),Now));
        var disarmed=d with {State=d.State! with {Settings=d.State.Settings with {Watering=d.State.Settings.Watering! with {Armed=false}}}};
        DeviceWateringProtocol.Command(disarmed,"stop",Command(d,null),Now);
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Command(disarmed,"start",Command(d),Now));
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Command(d,"force",Command(d),Now));
    }
    [Fact] public void StaleServiceBootAndRevisionChangesBlockStarts() {
        var d=Device();
        foreach(var state in new[]{d.State! with {Service=true},d.State! with {TelemetryAt=Now.AddSeconds(-16)},
            d.State! with {PersistenceFault=true},d.State! with {Watering=d.State.Watering! with {BootComplete=false}},
            d.State! with {Watering=d.State.Watering! with {HardwareEnabled=false}},d.State! with {BootId=Guid.NewGuid()}})
            Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Command(d with {State=state},"start",Command(d),Now));
        Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.Command(d,"start",Command(d) with {ExpectedRevision=2},Now));
        var automatic=d with {State=d.State! with {Settings=d.State.Settings with {Watering=d.State.Settings.Watering! with {Automatic=true}}}};
        DeviceWateringProtocol.Command(automatic,"start",Command(d),Now);
    }
    [Fact] public void WateringAcknowledgementsMustMatchTheExactCurrentRevision() {
        var d=Device();var request=Command(d);
        string Ack(string id,Guid boot,uint revision,bool applied=true,string reason="started")=>JsonSerializer.Serialize(new{version=2,id,bootId=boot,epoch=7,revision,applied,reason});
        Assert.Null(DeviceWateringProtocol.ReadAcknowledgement(Ack("other",request.BootId,3),"id",request));
        Assert.Null(DeviceWateringProtocol.ReadAcknowledgement(Ack("id",Guid.NewGuid(),3),"id",request));
        Assert.Null(DeviceWateringProtocol.ReadAcknowledgement(Ack("id",request.BootId,4),"id",request));
        Assert.Equal(3u,DeviceWateringProtocol.ReadAcknowledgement(Ack("id",request.BootId,3),"id",request)!.Revision);
        Assert.Contains("pausa",Assert.Throws<DeviceException>(()=>DeviceWateringProtocol.ReadAcknowledgement(Ack("id",request.BootId,3,false,"cooldown"),"id",request)).Message);
    }
}
