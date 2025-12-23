//
// Модель города из файла cities.json.
// Например:
// {
//   "name": "Москва",
//   "region": { "name": "Московская область" }
// }
// 
public class CityData
{
    //
    // Название города.
    // 
    public string? name { get; set; }

    //
    // Связанная область / регион.
    // 
    public RegionData? region { get; set; }
}

//
// Модель региона.
// 
public class RegionData
{
    //
    // Название региона.
    // 
    public string? name { get; set; }
    public string? fullname { get; set; }
}
