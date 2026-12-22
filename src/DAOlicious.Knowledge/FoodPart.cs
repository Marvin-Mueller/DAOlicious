namespace DAOlicious.Knowledge;

/// <summary>One food of a recipe line that names several, or says behind the food how it is kept.</summary>
/// <param name="Name">The name the lists are read by ("getrocknete nudeln").</param>
/// <param name="Written">The words of the line it was read from ("nudeln getrocknet"), to find what the line says of it.</param>
internal sealed record FoodPart(string Name, string Written);
