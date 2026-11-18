# Ingredientes, imágenes y notas por producto

El producto incorpora `Ingredients`, separado de `Description`, y el catálogo público lo muestra después de la descripción cuando tiene contenido.

Los pedidos aceptan `CustomerNote` por línea y lo persisten en `OrderItems`. La observación general permanece en `Orders.Notes`; las notas específicas no se muestran en el modal final de confirmación.

La API limita las nuevas cargas a tres imágenes activas por producto y conserva las imágenes históricas. La migración `ProductIngredientsAndOrderItemNotes` agrega los campos de forma aditiva. La configuración de imagen principal y la galería pública deben usar identificadores persistentes de imagen, nunca nombres ni posiciones.

La migración debe revisarse y aplicarse mediante el proceso controlado de despliegue. No se ejecuta automáticamente en producción.

## Galería y selección de imagen principal

El editor permite seleccionar hasta tres imágenes por producto desde un único control. Las imágenes seleccionadas se muestran inmediatamente en una galería horizontal tanto al crear como al editar el producto.

Cada imagen incluye un selector exclusivo para establecerla como principal. La API garantiza que solo una imagen del producto tenga `IsPrimary = true`; las consultas ordenan la principal antes de las demás. En un producto nuevo, la selección del radio button se conserva al guardar y se aplica después de cargar las imágenes.

El catálogo público muestra la imagen principal en un área aproximada de 400 × 200 píxeles y las imágenes restantes como miniaturas debajo. Al seleccionar una miniatura, se actualiza la imagen visible y se puede abrir en tamaño ampliado.

`Ingredients` se captura debajo de `Description` y se presenta en la vista pública con la etiqueta **Ingredientes**. El límite de tres imágenes y la selección de principal se validan en backend, manteniendo el aislamiento por tenant.
