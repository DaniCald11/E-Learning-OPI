# Fase 3 · Comercio y acceso

La ficha del catálogo permite al alumno crear una orden y abrir Checkout Pro sandbox. El servidor toma título, precio MXN y composición de la versión publicada. Mis compras permite retomar una orden pendiente. El resultado de checkout consulta el estado del backend. El panel Ventas permite filtrar órdenes y revisar sus transacciones.

## Configuración de Mercado Pago

El proceso de API lee las siguientes variables del entorno o de la configuración privada que carga `scripts/dev.py`.

| Variable | Uso |
|---|---|
| `MercadoPago__AccessToken` | Token del vendedor de prueba para Checkout Pro México |
| `MercadoPago__SellerId` | Identificador numérico del mismo vendedor de prueba |
| `MercadoPago__WebhookSecret` | Clave de firma de notificaciones de prueba |
| `MercadoPago__ReturnBaseUrl` | Origen del frontend para el retorno del checkout cuando difiere de App__PublicUrl |

En Mercado Pago Developers selecciona Checkout Pro vía Orders y el entorno Prueba. Registra la URL HTTPS temporal que apunta a /api/v1/webhooks/mercadopago y selecciona el evento Order (Mercado Pago). Guarda la clave de firma de ese entorno en la configuración privada. La API crea una order con POST /v1/orders y abre el checkout_url de esa orden de prueba. El comprador utiliza una cuenta de prueba distinta de la del vendedor. Para una prueba con el proveedor, Mercado Pago necesita alcanzar el webhook por HTTPS. En local se puede probar con transporte HTTP simulado y SQL Server real mediante `py scripts/dev.py test`. La suite crea y elimina una base aislada. Las migraciones de comercio son aditivas.

## Confirmación y acceso

La API verifica la firma HMAC del identificador del recurso y consulta GET /v1/orders/{id} al proveedor usando el token del servidor. Comprueba vendedor, modo de prueba, orden, importe y moneda. El evento y los cambios de estado y acceso se guardan en una transacción SQL. Un bloqueo por alumno serializa pagos de distintas órdenes que incluyen el mismo curso. La fecha de actualización del proveedor protege frente a eventos atrasados.

Cada partida pagada conserva su versión de producto. Sus derechos de curso apuntan a la versión de curso correspondiente. La matrícula es única por alumno y curso. El taller concede todos sus cursos; en esta fase solo el primero se puede abrir, salvo que otra compra permita abrir el mismo curso. El avance académico corresponde a Fase 4.

El reembolso total o contracargo revoca el acceso derivado de la orden, conservando la matrícula y los derechos de otras compras. Un reembolso parcial informado solo por importe mantiene el acceso porque la notificación no identifica partidas. Ventas permite revocar una partida concreta con un motivo auditado. Los reembolsos financieros se inician en Mercado Pago.

[Notificaciones de Orders](https://www.mercadopago.com.mx/developers/es/docs/checkout-pro-orders/notifications) · [Crear una order](https://www.mercadopago.com.mx/developers/es/docs/checkout-pro-orders/create-order)
