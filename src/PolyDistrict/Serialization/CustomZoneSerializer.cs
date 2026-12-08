using ICities;
using PolyDistrict.Managers;

namespace PolyDistrict.Serialization
{
    public sealed class CustomZoneSerializer : SerializableDataExtensionBase
    {
        public const string DataId = "PolyDistrict_CustomZones_v1";

        public override void OnLoadData()
        {
            base.OnLoadData();
            byte[] data = serializableDataManager.LoadData(DataId);
            if (data != null && data.Length > 0)
            {
                CustomZoneManager.Instance.LoadSerializedState(data);
            }
            else
            {
                CustomZoneManager.Instance.ClearAll();
            }
        }

        public override void OnSaveData()
        {
            base.OnSaveData();
            byte[] data = CustomZoneManager.Instance.SerializeState();
            serializableDataManager.SaveData(DataId, data);
        }
    }
}
