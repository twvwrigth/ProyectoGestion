CREATE DATABASE  IF NOT EXISTS `dboptica` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci */ /*!80016 DEFAULT ENCRYPTION='N' */;
USE `dboptica`;
-- MySQL dump 10.13  Distrib 8.0.44, for Win64 (x86_64)
--
-- Host: localhost    Database: dboptica
-- ------------------------------------------------------
-- Server version	8.0.44

/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!50503 SET NAMES utf8 */;
/*!40103 SET @OLD_TIME_ZONE=@@TIME_ZONE */;
/*!40103 SET TIME_ZONE='+00:00' */;
/*!40014 SET @OLD_UNIQUE_CHECKS=@@UNIQUE_CHECKS, UNIQUE_CHECKS=0 */;
/*!40014 SET @OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS, FOREIGN_KEY_CHECKS=0 */;
/*!40101 SET @OLD_SQL_MODE=@@SQL_MODE, SQL_MODE='NO_AUTO_VALUE_ON_ZERO' */;
/*!40111 SET @OLD_SQL_NOTES=@@SQL_NOTES, SQL_NOTES=0 */;

--
-- Table structure for table `ajuste_inventario`
--

DROP TABLE IF EXISTS `ajuste_inventario`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `ajuste_inventario` (
  `idAjuste` int NOT NULL AUTO_INCREMENT,
  `idProducto` int NOT NULL,
  `cantidadAntes` int NOT NULL,
  `cantidadDespues` int NOT NULL,
  `tipoAjuste` varchar(50) NOT NULL,
  `motivo` varchar(255) NOT NULL,
  `idEmpleado` int NOT NULL,
  `idEncargadoAutoriza` int DEFAULT NULL,
  `fecha` datetime NOT NULL,
  `idAutorizacion` int DEFAULT NULL,
  PRIMARY KEY (`idAjuste`),
  KEY `fk_aju_producto` (`idProducto`),
  KEY `fk_aju_empleado` (`idEmpleado`),
  KEY `fk_aju_encargado` (`idEncargadoAutoriza`),
  KEY `fk_aju_autorizacion` (`idAutorizacion`),
  CONSTRAINT `fk_aju_autorizacion` FOREIGN KEY (`idAutorizacion`) REFERENCES `autorizacion` (`idAutorizacion`),
  CONSTRAINT `fk_aju_empleado` FOREIGN KEY (`idEmpleado`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_aju_encargado` FOREIGN KEY (`idEncargadoAutoriza`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_aju_producto` FOREIGN KEY (`idProducto`) REFERENCES `producto` (`idProducto`)
) ENGINE=InnoDB AUTO_INCREMENT=3 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `ajuste_inventario`
--

LOCK TABLES `ajuste_inventario` WRITE;
/*!40000 ALTER TABLE `ajuste_inventario` DISABLE KEYS */;
INSERT INTO `ajuste_inventario` VALUES (1,1,6,5,'Salida por venta','Venta mostrador #3',2,NULL,'2026-11-29 17:21:28',NULL),(2,3,2,0,'Ajuste','Merma por daño en exhibición',2,1,'2026-11-28 20:21:28',NULL);
/*!40000 ALTER TABLE `ajuste_inventario` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `autorizacion`
--

DROP TABLE IF EXISTS `autorizacion`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `autorizacion` (
  `idAutorizacion` int NOT NULL AUTO_INCREMENT,
  `tipoAccion` varchar(100) NOT NULL,
  `folioReferencia` varchar(50) DEFAULT NULL,
  `idEmpleadoSolicita` int NOT NULL,
  `idEncargadoAutoriza` int DEFAULT NULL,
  `fechaSolicitud` datetime NOT NULL,
  `fechaResolucion` datetime DEFAULT NULL,
  `estado` varchar(20) NOT NULL DEFAULT 'Pendiente',
  `motivo` varchar(255) NOT NULL,
  `detalle` varchar(255) DEFAULT NULL,
  `montoADevolver` decimal(10,2) DEFAULT NULL,
  `usada` tinyint(1) NOT NULL DEFAULT '0',
  PRIMARY KEY (`idAutorizacion`),
  KEY `fk_aut_solicita` (`idEmpleadoSolicita`),
  KEY `fk_aut_encargado` (`idEncargadoAutoriza`),
  CONSTRAINT `fk_aut_encargado` FOREIGN KEY (`idEncargadoAutoriza`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_aut_solicita` FOREIGN KEY (`idEmpleadoSolicita`) REFERENCES `empleado` (`idEmpleado`)
) ENGINE=InnoDB AUTO_INCREMENT=5 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `autorizacion`
--

LOCK TABLES `autorizacion` WRITE;
/*!40000 ALTER TABLE `autorizacion` DISABLE KEYS */;
INSERT INTO `autorizacion` VALUES (1,'Cancelación de Pedido','2',2,NULL,'2026-11-29 19:21:28',NULL,'Pendiente','El cliente ya no quiere los lentes, prefiere esperar.',NULL,NULL,0),(2,'Descuento Manual en Venta','VTA-3',3,1,'2026-11-29 18:21:28','2026-11-29 19:51:28','Aprobada','Cliente frecuente, descuento del 10%.',NULL,NULL,0),(3,'RetiroEfectivo',NULL,2,1,'2026-11-28 20:21:28','2026-11-28 20:21:28','Rechazada','Retiro de $500.00 para pago a proveedor.','Rechazado: sin justificación del gasto.',NULL,0),(4,'CancelacionVenta','VTA-6',3,1,'2026-11-28 20:21:28','2026-11-28 20:21:28','Aprobada','Cancelación total de la venta.','Cancelación total, reembolso completo.',NULL,1);
/*!40000 ALTER TABLE `autorizacion` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `bitacora`
--

DROP TABLE IF EXISTS `bitacora`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `bitacora` (
  `idReporte` int NOT NULL AUTO_INCREMENT,
  `idEmpleado` int NOT NULL,
  `idEncargado` int NOT NULL,
  `FechaReporte` date NOT NULL,
  `fecha_hora` datetime DEFAULT NULL,
  `tipo_accion` varchar(100) DEFAULT NULL,
  `estado` varchar(20) DEFAULT NULL,
  `folio_referencia` varchar(50) DEFAULT NULL,
  `motivo` varchar(255) DEFAULT NULL,
  `cambioRealizado` varchar(255) DEFAULT NULL,
  PRIMARY KEY (`idReporte`),
  KEY `fk_bitacora_empleado` (`idEmpleado`),
  KEY `fk_bitacora_encargado` (`idEncargado`),
  CONSTRAINT `fk_bitacora_empleado` FOREIGN KEY (`idEmpleado`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_bitacora_encargado` FOREIGN KEY (`idEncargado`) REFERENCES `empleado` (`idEmpleado`)
) ENGINE=InnoDB AUTO_INCREMENT=4 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `bitacora`
--

LOCK TABLES `bitacora` WRITE;
/*!40000 ALTER TABLE `bitacora` DISABLE KEYS */;
INSERT INTO `bitacora` VALUES (1,3,1,'2026-11-29','2026-11-28 20:21:28','CancelacionVenta','Aprobada','VTA-6','Cancelación total de la venta.','Venta #6 cancelada y reembolsada ($3,500.00).'),(2,2,1,'2026-11-29','2026-11-29 18:21:28','Devolución','Aprobada','5','Lente de contacto defectuoso.','Devolución parcial de $200.00 en venta #5.'),(3,2,1,'2026-11-29','2026-11-29 17:21:28','RetiroEfectivo','Aprobada',NULL,'Pago de mensajería.','Retiro de $150.00 en efectivo.');
/*!40000 ALTER TABLE `bitacora` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `cajaturno`
--

DROP TABLE IF EXISTS `cajaturno`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `cajaturno` (
  `idCajaTurno` int NOT NULL AUTO_INCREMENT,
  `idEmpleado` int NOT NULL,
  `fechaApertura` datetime NOT NULL,
  `fondoInicial` decimal(10,2) NOT NULL,
  `estado` varchar(20) NOT NULL DEFAULT 'Abierta',
  `fechaCierre` datetime DEFAULT NULL,
  `efectivoEsperado` decimal(10,2) DEFAULT NULL,
  `efectivoContado` decimal(10,2) DEFAULT NULL,
  `diferencia` decimal(10,2) DEFAULT NULL,
  `comentarioDiferencia` text,
  PRIMARY KEY (`idCajaTurno`),
  KEY `fk_caja_empleado` (`idEmpleado`),
  CONSTRAINT `fk_caja_empleado` FOREIGN KEY (`idEmpleado`) REFERENCES `empleado` (`idEmpleado`)
) ENGINE=InnoDB AUTO_INCREMENT=4 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `cajaturno`
--

LOCK TABLES `cajaturno` WRITE;
/*!40000 ALTER TABLE `cajaturno` DISABLE KEYS */;
INSERT INTO `cajaturno` VALUES (1,2,'2026-11-29 09:00:00',1500.00,'Abierta',NULL,NULL,NULL,NULL,NULL),(2,2,'2026-11-28 09:00:00',1500.00,'Cerrada','2026-11-28 19:00:00',5735.00,5735.00,0.00,NULL),(3,2,'2026-11-27 09:00:00',1500.00,'Cerrada','2026-11-27 19:00:00',1500.00,1450.00,-50.00,'Faltante de $50.00 al cierre, autorizado por el encargado.');
/*!40000 ALTER TABLE `cajaturno` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `categoria`
--

DROP TABLE IF EXISTS `categoria`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `categoria` (
  `idCategoria` int NOT NULL AUTO_INCREMENT,
  `nombreCategoria` varchar(50) NOT NULL,
  `camposRequeridos` json DEFAULT NULL,
  PRIMARY KEY (`idCategoria`)
) ENGINE=InnoDB AUTO_INCREMENT=6 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `categoria`
--

LOCK TABLES `categoria` WRITE;
/*!40000 ALTER TABLE `categoria` DISABLE KEYS */;
INSERT INTO `categoria` VALUES (1,'Armazones Oftálmicos','[\"Marca\", \"Material\", \"Color\", \"TipoAro\"]'),(2,'Lentes de Sol','[\"Marca\", \"Polarizado\", \"FiltroUV\", \"Color\"]'),(3,'Lentes de Contacto','[\"Marca\", \"Duracion\", \"ContenidoCaja\"]'),(4,'Soluciones y Gotas','[\"Marca\", \"ContenidoML\", \"Funcion\"]'),(5,'Accesorios','[\"Material\", \"Color\"]');
/*!40000 ALTER TABLE `categoria` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `clase_precio`
--

DROP TABLE IF EXISTS `clase_precio`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `clase_precio` (
  `idClasePrecio` int NOT NULL AUTO_INCREMENT,
  `nombre` varchar(20) NOT NULL,
  `rangoMinimo` int DEFAULT NULL,
  `rangoMaximo` int DEFAULT NULL,
  PRIMARY KEY (`idClasePrecio`)
) ENGINE=InnoDB AUTO_INCREMENT=4 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `clase_precio`
--

LOCK TABLES `clase_precio` WRITE;
/*!40000 ALTER TABLE `clase_precio` DISABLE KEYS */;
INSERT INTO `clase_precio` VALUES (1,'Económica',500,1200),(2,'Intermedia',1201,2800),(3,'Premium',2801,7500);
/*!40000 ALTER TABLE `clase_precio` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `cliente`
--

DROP TABLE IF EXISTS `cliente`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `cliente` (
  `idCliente` int NOT NULL AUTO_INCREMENT,
  `nombre` varchar(255) NOT NULL,
  `telefono` varchar(10) DEFAULT NULL,
  `avisoPrivacidad` tinyint(1) DEFAULT '0',
  PRIMARY KEY (`idCliente`)
) ENGINE=InnoDB AUTO_INCREMENT=9 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `cliente`
--

LOCK TABLES `cliente` WRITE;
/*!40000 ALTER TABLE `cliente` DISABLE KEYS */;
INSERT INTO `cliente` VALUES (1,'Alejandro Ramírez Cruz','2291457890',1),(2,'Mariana Delgado Soto','2292345612',1),(3,'José Luis Hernández','2298765432',0),(4,'Pedro Luna Vega',NULL,1);
/*!40000 ALTER TABLE `cliente` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `cotizacion`
--

DROP TABLE IF EXISTS `cotizacion`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `cotizacion` (
  `idCotizacion` int NOT NULL AUTO_INCREMENT,
  `idCliente` int NOT NULL,
  `idEmpleado` int NOT NULL,
  `idReceta` int NOT NULL,
  `fechaCotizo` date NOT NULL,
  `totalCalculado` decimal(10,2) NOT NULL,
  `fechaExpiracion` date NOT NULL,
  `bonificacionExamen` tinyint(1) DEFAULT '0',
  `receta` tinyint(1) DEFAULT '1',
  `detalleCotizacion` varchar(500) DEFAULT NULL,
  `descuento` decimal(10,2) NOT NULL DEFAULT '0.00',
  `idVentaExamenBonificado` int DEFAULT NULL,
  PRIMARY KEY (`idCotizacion`),
  KEY `fk_cotizacion_cliente` (`idCliente`),
  KEY `fk_cotizacion_empleado` (`idEmpleado`),
  KEY `fk_cotizacion_receta` (`idReceta`),
  KEY `fk_cot_examen_credito` (`idVentaExamenBonificado`),
  CONSTRAINT `fk_cot_examen_credito` FOREIGN KEY (`idVentaExamenBonificado`) REFERENCES `venta` (`folioVenta`) ON DELETE SET NULL,
  CONSTRAINT `fk_cotizacion_cliente` FOREIGN KEY (`idCliente`) REFERENCES `cliente` (`idCliente`),
  CONSTRAINT `fk_cotizacion_empleado` FOREIGN KEY (`idEmpleado`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_cotizacion_receta` FOREIGN KEY (`idReceta`) REFERENCES `receta` (`idReceta`)
) ENGINE=InnoDB AUTO_INCREMENT=13 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `cotizacion`
--

LOCK TABLES `cotizacion` WRITE;
/*!40000 ALTER TABLE `cotizacion` DISABLE KEYS */;
INSERT INTO `cotizacion` VALUES (1,1,2,1,'2026-11-29',4600.00,'2026-12-14',1,1,'Armazón Ray-Ban Clubmaster ($3,200) + Micas Policarbonato Luz Azul ($1,650) - Bonificación examen ($250)',0.00,NULL),(2,2,2,2,'2026-11-09',5100.00,'2026-11-28',1,1,'Armazón Oakley Holbrook Rx ($2,450) + Micas Transitions Gen S ($2,900) - Bonificación examen ($250)',0.00,NULL),(3,3,3,3,'2026-11-29',3400.00,'2026-12-14',0,1,'Armazón propio del cliente + Micas High Index 1.67 ($3,400)',0.00,NULL),(4,1,2,1,'2026-11-26',4600.00,'2026-12-14',1,1,'Armazón Ray-Ban Clubmaster ($3,200) + Micas Policarbonato Luz Azul ($1,650) - Bonificación examen ($250)',0.00,NULL);
/*!40000 ALTER TABLE `cotizacion` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `detalle_venta`
--

DROP TABLE IF EXISTS `detalle_venta`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `detalle_venta` (
  `idDetalleVenta` int NOT NULL AUTO_INCREMENT,
  `folioVenta` int NOT NULL,
  `idProducto` int NOT NULL,
  `cantidad` int NOT NULL,
  `precioUnitario` decimal(10,2) NOT NULL,
  `subtotal` decimal(10,2) NOT NULL,
  `descuento` decimal(10,2) NOT NULL DEFAULT '0.00',
  PRIMARY KEY (`idDetalleVenta`),
  UNIQUE KEY `uq_detalle_venta` (`folioVenta`,`idProducto`),
  KEY `fk_dv_venta` (`folioVenta`),
  KEY `fk_dv_producto` (`idProducto`),
  CONSTRAINT `fk_dv_producto` FOREIGN KEY (`idProducto`) REFERENCES `producto` (`idProducto`) ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `fk_dv_venta` FOREIGN KEY (`folioVenta`) REFERENCES `venta` (`folioVenta`) ON DELETE CASCADE ON UPDATE CASCADE,
  CONSTRAINT `chk_dv_cantidad` CHECK ((`cantidad` > 0)),
  CONSTRAINT `chk_dv_precio` CHECK ((`precioUnitario` >= 0)),
  CONSTRAINT `chk_dv_subtotal` CHECK ((`subtotal` = (`cantidad` * `precioUnitario`)))
) ENGINE=InnoDB AUTO_INCREMENT=19 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `detalle_venta`
--

LOCK TABLES `detalle_venta` WRITE;
/*!40000 ALTER TABLE `detalle_venta` DISABLE KEYS */;
INSERT INTO `detalle_venta` VALUES (1,1,10,1,920.00,920.00,0.00),(2,2,10,1,2300.00,2300.00,0.00),(3,3,1,1,3200.00,3200.00,0.00),(4,4,2,1,2450.00,2450.00,0.00),(5,5,5,1,890.00,890.00,0.00),(6,6,4,1,3500.00,3500.00,0.00),(7,7,10,1,250.00,250.00,0.00),(8,8,10,1,3400.00,3400.00,0.00),(9,9,10,1,1020.00,1020.00,0.00),(10,10,11,1,180.00,180.00,0.00);
/*!40000 ALTER TABLE `detalle_venta` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `devolucion`
--

DROP TABLE IF EXISTS `devolucion`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `devolucion` (
  `idDevolucion` int NOT NULL AUTO_INCREMENT,
  `folioVenta` int NOT NULL,
  `idEmpleado` int NOT NULL,
  `idEncargadoAutoriza` int DEFAULT NULL,
  `fecha` datetime NOT NULL,
  `monto` decimal(10,2) NOT NULL,
  `cantidadDevuelta` int NOT NULL DEFAULT '1',
  `formaPagoDevolucion` varchar(20) NOT NULL,
  `motivo` varchar(255) NOT NULL,
  `estado` varchar(20) NOT NULL DEFAULT 'Completada',
  `idAutorizacion` int DEFAULT NULL,
  PRIMARY KEY (`idDevolucion`),
  KEY `fk_dev_venta` (`folioVenta`),
  KEY `fk_dev_empleado` (`idEmpleado`),
  KEY `fk_dev_encargado` (`idEncargadoAutoriza`),
  KEY `fk_dev_autorizacion` (`idAutorizacion`),
  CONSTRAINT `fk_dev_autorizacion` FOREIGN KEY (`idAutorizacion`) REFERENCES `autorizacion` (`idAutorizacion`),
  CONSTRAINT `fk_dev_empleado` FOREIGN KEY (`idEmpleado`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_dev_encargado` FOREIGN KEY (`idEncargadoAutoriza`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_dev_venta` FOREIGN KEY (`folioVenta`) REFERENCES `venta` (`folioVenta`)
) ENGINE=InnoDB AUTO_INCREMENT=3 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `devolucion`
--

LOCK TABLES `devolucion` WRITE;
/*!40000 ALTER TABLE `devolucion` DISABLE KEYS */;
INSERT INTO `devolucion` VALUES (1,5,2,1,'2026-11-29 18:21:28',200.00,1,'Efectivo','Lente de contacto defectuoso, se devuelve 1 pieza.','Completada',NULL),(2,6,3,1,'2026-11-28 20:21:28',3500.00,1,'Efectivo','Cancelación total de la venta.','Completada',4);
/*!40000 ALTER TABLE `devolucion` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `empleado`
--

DROP TABLE IF EXISTS `empleado`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `empleado` (
  `idEmpleado` int NOT NULL AUTO_INCREMENT,
  `idRol` int NOT NULL,
  `idLaboratorio` int DEFAULT NULL,
  `nombre` varchar(255) NOT NULL,
  `usuario` varchar(40) NOT NULL,
  `contrasena` varchar(255) NOT NULL,
  `activo` tinyint(1) DEFAULT '1',
  `intentosContrasena` int DEFAULT '0',
  `bloqueadoHasta` datetime DEFAULT NULL,
  PRIMARY KEY (`idEmpleado`),
  UNIQUE KEY `usuario` (`usuario`),
  KEY `fk_empleado_rol` (`idRol`),
  KEY `fk_empleado_laboratorio` (`idLaboratorio`),
  CONSTRAINT `fk_empleado_laboratorio` FOREIGN KEY (`idLaboratorio`) REFERENCES `laboratorio` (`idLaboratorio`),
  CONSTRAINT `fk_empleado_rol` FOREIGN KEY (`idRol`) REFERENCES `rol` (`idRol`)
) ENGINE=InnoDB AUTO_INCREMENT=19 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `empleado`
--

LOCK TABLES `empleado` WRITE;
/*!40000 ALTER TABLE `empleado` DISABLE KEYS */;
INSERT INTO `empleado` VALUES (1,1,NULL,'Luis David Sosa Fernandez','sosa','PBKDF2$100000$B4iOSKvjKoB26l89aPh8cA==$J9oDdUZgSojJIlBatwLrfCL9tHTGsUEaAifQEgzZmFU=',1,0,NULL),(2,2,NULL,'Laura Sánchez','lsanchez','PBKDF2$100000$/iVTC4RXfGg6EjBB9SIcXw==$2zUGwse66upgokAXtBjxP+z7rIvBYiwWbxY5tw6dxLo=',1,0,NULL),(3,2,NULL,'Diego Morales','dmorales','PBKDF2$100000$kO/yzD9N33tzBjmWvJkAHQ==$PGSyuDtE2BENNtP3HvCeO4BNXFFqXoQD/UYh/FPH5dA=',1,0,NULL),(4,3,NULL,'Dra. Fernanda Ortiz','fortiz','PBKDF2$100000$RB2ddRjZzz0dl0KaspOswg==$BxzDdJ9pdl9hHK+RME2YbsX3GfFgjDdV0aXgnC1CZq0=',1,0,NULL),(5,4,1,'Carlos Domínguez','cdominguez','PBKDF2$100000$PkzA0EQ7tsO/VXsDAQLXIQ==$xd/CJ7ll4OEe9ffzW5DGdHl3OQ4ju0FOV1TDsyuVXzU=',1,0,NULL),(6,4,2,'Héctor Vargas','hvargas','PBKDF2$100000$n2JFspAlF/nBD+BaxfhOag==$C+TNvFCw9j8qR0ttQNsXq+Q37XPNVXaV5T+fvN8wu74=',1,0,NULL),(7,2,NULL,'Sofía Mendoza Ruiz','smendoza','PBKDF2$100000$rHUXd0eMRS5rXGywuKFlpg==$E4htfQtmdsxf3+uy40UTj1hS0LUWi5wk7J4t731X6lM=',0,0,NULL),(8,4,NULL,'Paola Ruiz','pruiz','PBKDF2$100000$PeF91xt76iTAz4AHY6pGaQ==$7uxJWlLfKBPxDWcimaDexs8o0zqtZJ73GSTJ9TS0HsI=',1,0,NULL);
/*!40000 ALTER TABLE `empleado` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `historial_pedido`
--

DROP TABLE IF EXISTS `historial_pedido`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `historial_pedido` (
  `idHistorial` int NOT NULL AUTO_INCREMENT,
  `folioPedido` int NOT NULL,
  `idEmpleado` int NOT NULL,
  `estado` varchar(50) NOT NULL,
  `fechaCambio` datetime NOT NULL,
  `comentario` varchar(255) DEFAULT NULL,
  PRIMARY KEY (`idHistorial`),
  KEY `fk_historial_pedido` (`folioPedido`),
  KEY `fk_historial_empleado` (`idEmpleado`),
  CONSTRAINT `fk_historial_empleado` FOREIGN KEY (`idEmpleado`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_historial_pedido` FOREIGN KEY (`folioPedido`) REFERENCES `pedido` (`folioPedido`)
) ENGINE=InnoDB AUTO_INCREMENT=23 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `historial_pedido`
--

LOCK TABLES `historial_pedido` WRITE;
/*!40000 ALTER TABLE `historial_pedido` DISABLE KEYS */;
INSERT INTO `historial_pedido` VALUES (1,1,2,'Registrado','2026-11-27 20:21:28','Pedido registrado con 20% de anticipo ($920.00).'),(2,1,5,'En laboratorio','2026-11-28 20:21:28','Biselado y montaje iniciado en taller propio.'),(3,2,2,'Registrado','2026-11-26 20:21:28','Pedido registrado con 50% de anticipo ($2,300.00).'),(4,2,2,'Listo para entrega','2026-11-28 20:21:28','Se notificó al cliente vía WhatsApp.'),(5,3,3,'Registrado','2026-11-24 20:21:28','Pedido registrado con 20% de anticipo ($1,020.00).'),(6,3,1,'Con incidencia','2026-11-27 20:21:28','Laboratorio reporta falla en tratamiento AR; se repite mica sin costo.'),(7,4,2,'Registrado','2026-11-28 20:21:28','Pedido registrado, anticipo del 100% ($3,400.00).'),(8,4,5,'Recibido en óptica','2026-11-29 08:21:28','Recibido de taller propio, graduación verificada.'),(9,5,3,'Registrado','2026-11-25 20:21:28','Pedido registrado, sin anticipo.'),(10,5,1,'Cancelado','2026-11-26 20:21:28','Cancelado. Motivo: el cliente ya no lo quiere.'),(11,6,3,'Registrado','2026-11-29 15:21:28','Pedido registrado con 20% de anticipo ($680.00).'),(12,6,5,'En control de calidad','2026-11-29 19:21:28','Control de calidad en curso.');
/*!40000 ALTER TABLE `historial_pedido` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `historial_reparacion`
--

DROP TABLE IF EXISTS `historial_reparacion`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `historial_reparacion` (
  `idHistorial` int NOT NULL AUTO_INCREMENT,
  `folioReparacion` int NOT NULL,
  `idEmpleado` int NOT NULL,
  `estado` varchar(50) NOT NULL,
  `fechaCambio` datetime NOT NULL,
  `comentario` varchar(255) DEFAULT NULL,
  PRIMARY KEY (`idHistorial`),
  KEY `fk_historial_reparacion` (`folioReparacion`),
  KEY `fk_historial_rep_empleado` (`idEmpleado`),
  CONSTRAINT `fk_historial_rep_empleado` FOREIGN KEY (`idEmpleado`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_historial_reparacion` FOREIGN KEY (`folioReparacion`) REFERENCES `reparacion` (`folioReparacion`)
) ENGINE=InnoDB AUTO_INCREMENT=8 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `historial_reparacion`
--

LOCK TABLES `historial_reparacion` WRITE;
/*!40000 ALTER TABLE `historial_reparacion` DISABLE KEYS */;
INSERT INTO `historial_reparacion` VALUES (1,3,2,'Recibida','2026-11-27 20:21:28','Reparación recibida.'),(2,3,2,'Lista','2026-11-28 20:21:28',NULL),(3,3,2,'Entregada','2026-11-29 17:21:28','Cobrada en caja (venta #10, $180.00 Efectivo).'),(4,4,3,'Recibida','2026-11-28 20:21:28','Reparación recibida.'),(5,4,3,'Lista','2026-11-29 18:21:28',NULL),(6,5,2,'Recibida','2026-11-28 20:21:28','Reparación recibida.'),(7,5,2,'No reparable','2026-11-29 18:21:28','No se puede reparar: el puente está fracturado en dos partes y no hay refacción del modelo.');
/*!40000 ALTER TABLE `historial_reparacion` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `inventario`
--

DROP TABLE IF EXISTS `inventario`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `inventario` (
  `idEntrada` int NOT NULL AUTO_INCREMENT,
  `idProducto` int NOT NULL,
  `proveedor` varchar(30) DEFAULT NULL,
  `fechaEntrada` date NOT NULL,
  `cantidad` int NOT NULL,
  PRIMARY KEY (`idEntrada`),
  KEY `fk_inventario_producto` (`idProducto`),
  CONSTRAINT `fk_inventario_producto` FOREIGN KEY (`idProducto`) REFERENCES `producto` (`idProducto`)
) ENGINE=InnoDB AUTO_INCREMENT=6 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `inventario`
--

LOCK TABLES `inventario` WRITE;
/*!40000 ALTER TABLE `inventario` DISABLE KEYS */;
INSERT INTO `inventario` VALUES (1,1,'Luxottica México','2026-11-19',10),(2,2,'Luxottica México','2026-11-19',15),(3,5,'Distribuidora Óptica MX','2026-11-24',20);
/*!40000 ALTER TABLE `inventario` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `laboratorio`
--

DROP TABLE IF EXISTS `laboratorio`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `laboratorio` (
  `idLaboratorio` int NOT NULL AUTO_INCREMENT,
  `nombre` varchar(100) NOT NULL,
  `telefono` varchar(10) DEFAULT NULL,
  `tiempoEntrega` varchar(50) DEFAULT NULL,
  `tipoLaboratorio` varchar(7) DEFAULT NULL,
  `activo` tinyint(1) DEFAULT '1',
  PRIMARY KEY (`idLaboratorio`)
) ENGINE=InnoDB AUTO_INCREMENT=4 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `laboratorio`
--

LOCK TABLES `laboratorio` WRITE;
/*!40000 ALTER TABLE `laboratorio` DISABLE KEYS */;
INSERT INTO `laboratorio` VALUES (1,'Taller Óptico Central (Propio)','2299314500','1 a 2 días hábiles','Interno',1),(2,'Laboratorios Essilor Veracruz','2299328810','4 a 6 días hábiles','Externo',1),(3,'Óptica Industrial del Golfo','2299351290','3 a 5 días hábiles','Externo',0);
/*!40000 ALTER TABLE `laboratorio` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `lista_espera`
--

DROP TABLE IF EXISTS `lista_espera`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `lista_espera` (
  `idLista` int NOT NULL AUTO_INCREMENT,
  `idCliente` int NOT NULL,
  `horaLlegada` datetime NOT NULL,
  `ClienteAtendido` tinyint(1) DEFAULT '0',
  PRIMARY KEY (`idLista`),
  KEY `fk_lista_cliente` (`idCliente`),
  CONSTRAINT `fk_lista_cliente` FOREIGN KEY (`idCliente`) REFERENCES `cliente` (`idCliente`)
) ENGINE=InnoDB AUTO_INCREMENT=6 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `lista_espera`
--

LOCK TABLES `lista_espera` WRITE;
/*!40000 ALTER TABLE `lista_espera` DISABLE KEYS */;
INSERT INTO `lista_espera` VALUES (1,1,'2026-11-29 19:51:28',0),(2,2,'2026-11-29 18:21:28',1),(3,3,'2026-11-29 19:21:28',0);
/*!40000 ALTER TABLE `lista_espera` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `micas`
--

DROP TABLE IF EXISTS `micas`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `micas` (
  `IdMica` int NOT NULL AUTO_INCREMENT,
  `Material` varchar(100) NOT NULL,
  `Tratamiento` varchar(100) DEFAULT NULL,
  `RangoGraduacion` varchar(100) DEFAULT NULL,
  `Precio` decimal(18,2) NOT NULL,
  PRIMARY KEY (`IdMica`),
  UNIQUE KEY `uq_mica` (`Material`,`Tratamiento`,`RangoGraduacion`)
) ENGINE=InnoDB AUTO_INCREMENT=7 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `micas`
--

LOCK TABLES `micas` WRITE;
/*!40000 ALTER TABLE `micas` DISABLE KEYS */;
INSERT INTO `micas` VALUES (1,'CR-39','Blanco (Sin tratamiento)','Esf -4.00 a +4.00 / Cil -2.00',650.00),(2,'CR-39','Antirreflejante Básico','Esf -4.00 a +4.00 / Cil -2.00',950.00),(3,'Policarbonato','Antirreflejante + Filtro Luz Azul','Esf -6.00 a +6.00 / Cil -3.00',1650.00),(4,'Policarbonato','Fotocromático Transitions Gen S','Esf -6.00 a +6.00 / Cil -3.00',2900.00),(5,'High Index 1.67','Antirreflejante Hidrofóbico + Luz Azul','Esf -10.00 a +8.00 / Cil -4.00',3400.00);
/*!40000 ALTER TABLE `micas` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `movimientocaja`
--

DROP TABLE IF EXISTS `movimientocaja`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `movimientocaja` (
  `idMovimiento` int NOT NULL AUTO_INCREMENT,
  `idCajaTurno` int NOT NULL,
  `tipo` varchar(20) NOT NULL,
  `monto` decimal(10,2) NOT NULL,
  `motivo` varchar(255) NOT NULL,
  `fecha` datetime NOT NULL,
  PRIMARY KEY (`idMovimiento`),
  KEY `fk_movimiento_caja` (`idCajaTurno`),
  CONSTRAINT `fk_movimiento_caja` FOREIGN KEY (`idCajaTurno`) REFERENCES `cajaturno` (`idCajaTurno`)
) ENGINE=InnoDB AUTO_INCREMENT=4 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `movimientocaja`
--

LOCK TABLES `movimientocaja` WRITE;
/*!40000 ALTER TABLE `movimientocaja` DISABLE KEYS */;
INSERT INTO `movimientocaja` VALUES (1,1,'Salida',150.00,'Pago de mensajería local para envío de pedidos a laboratorio','2026-11-29 17:21:28'),(2,1,'Entrada',500.00,'Reposición de morralla para cambio en mostrador','2026-11-29 18:21:28'),(3,2,'Salida',85.00,'Compra de agua embotellada e insumos de limpieza','2026-11-28 20:21:28');
/*!40000 ALTER TABLE `movimientocaja` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `pago_venta`
--

DROP TABLE IF EXISTS `pago_venta`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `pago_venta` (
  `idPago` int NOT NULL AUTO_INCREMENT,
  `folioVenta` int NOT NULL,
  `formaPago` varchar(20) NOT NULL,
  `monto` decimal(10,2) NOT NULL,
  `referencia` varchar(100) DEFAULT NULL,
  PRIMARY KEY (`idPago`),
  KEY `fk_pago_venta` (`folioVenta`),
  CONSTRAINT `fk_pago_venta` FOREIGN KEY (`folioVenta`) REFERENCES `venta` (`folioVenta`) ON DELETE CASCADE
) ENGINE=InnoDB AUTO_INCREMENT=12 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `pago_venta`
--

LOCK TABLES `pago_venta` WRITE;
/*!40000 ALTER TABLE `pago_venta` DISABLE KEYS */;
INSERT INTO `pago_venta` VALUES (1,1,'Efectivo',920.00,NULL),(2,2,'Tarjeta',2300.00,'**** 1234'),(3,3,'Efectivo',3200.00,NULL),(4,4,'Efectivo',1000.00,NULL),(5,4,'Tarjeta',1450.00,'**** 5678'),(6,5,'Efectivo',890.00,NULL),(7,6,'Efectivo',3500.00,NULL),(8,7,'Efectivo',250.00,NULL),(9,8,'Efectivo',3400.00,NULL),(10,9,'Tarjeta',1020.00,'**** 9012'),(11,10,'Efectivo',180.00,NULL);
/*!40000 ALTER TABLE `pago_venta` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `parametro_negocio`
--

DROP TABLE IF EXISTS `parametro_negocio`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `parametro_negocio` (
  `idParametro` int NOT NULL AUTO_INCREMENT,
  `precioExamen` decimal(10,2) NOT NULL DEFAULT '250.00',
  `vigenciaBonificacion` int NOT NULL DEFAULT '30',
  `anticipoMinimo` int NOT NULL DEFAULT '50',
  `limiteDescuentoVendedor` decimal(5,2) NOT NULL DEFAULT '10.00',
  PRIMARY KEY (`idParametro`)
) ENGINE=InnoDB AUTO_INCREMENT=2 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `parametro_negocio`
--

LOCK TABLES `parametro_negocio` WRITE;
/*!40000 ALTER TABLE `parametro_negocio` DISABLE KEYS */;
INSERT INTO `parametro_negocio` VALUES (1,250.00,30,20,10.00);
/*!40000 ALTER TABLE `parametro_negocio` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `pedido`
--

DROP TABLE IF EXISTS `pedido`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `pedido` (
  `folioPedido` int NOT NULL AUTO_INCREMENT,
  `idCliente` int NOT NULL,
  `idCotizacion` int NOT NULL,
  `idLaboratorio` int NOT NULL,
  `fechaRegisEp` date NOT NULL,
  `fechaPromesa` date DEFAULT NULL,
  `fechaEntregaReal` datetime DEFAULT NULL,
  `anticipo` tinyint(1) DEFAULT '0',
  `anticipoTotal` decimal(10,2) DEFAULT NULL,
  `saldoPendiente` decimal(10,2) NOT NULL,
  `estado` varchar(50) NOT NULL,
  `telefono` varchar(10) NOT NULL,
  PRIMARY KEY (`folioPedido`),
  KEY `fk_pedido_cliente` (`idCliente`),
  KEY `fk_cotizacion_pedido` (`idCotizacion`),
  KEY `fk_pedido_laboratorio` (`idLaboratorio`),
  CONSTRAINT `fk_cotizacion_pedido` FOREIGN KEY (`idCotizacion`) REFERENCES `cotizacion` (`idCotizacion`),
  CONSTRAINT `fk_pedido_cliente` FOREIGN KEY (`idCliente`) REFERENCES `cliente` (`idCliente`),
  CONSTRAINT `fk_pedido_laboratorio` FOREIGN KEY (`idLaboratorio`) REFERENCES `laboratorio` (`idLaboratorio`)
) ENGINE=InnoDB AUTO_INCREMENT=13 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `pedido`
--

LOCK TABLES `pedido` WRITE;
/*!40000 ALTER TABLE `pedido` DISABLE KEYS */;
INSERT INTO `pedido` VALUES (1,1,1,1,'2026-11-27','2026-11-30',NULL,1,920.00,3680.00,'En laboratorio','2291457890'),(2,1,4,1,'2026-11-26','2026-11-29',NULL,1,2300.00,2300.00,'Listo para entrega','2291457890'),(3,2,2,2,'2026-11-24','2026-11-27',NULL,1,1020.00,4080.00,'Con incidencia','2292345612'),(4,3,3,1,'2026-11-28','2026-12-04',NULL,1,3400.00,0.00,'Recibido en óptica','2298765432'),(5,2,2,2,'2026-11-25','2026-12-02',NULL,0,NULL,5100.00,'Cancelado','2292345612'),(6,3,3,1,'2026-11-29','2026-12-06',NULL,1,680.00,2720.00,'En control de calidad','2298765432');
/*!40000 ALTER TABLE `pedido` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `producto`
--

DROP TABLE IF EXISTS `producto`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `producto` (
  `idProducto` int NOT NULL AUTO_INCREMENT,
  `idCategoria` int NOT NULL DEFAULT '1',
  `idClasePrecio` int DEFAULT NULL,
  `nombre` varchar(20) NOT NULL,
  `existencia` int DEFAULT '0',
  `promocion` tinyint(1) DEFAULT '0',
  `precio` decimal(10,2) NOT NULL,
  `detallesTecnicos` json DEFAULT NULL,
  `activo` tinyint(1) NOT NULL DEFAULT '1',
  `fecha_baja` datetime DEFAULT NULL,
  PRIMARY KEY (`idProducto`),
  KEY `fk_producto_clase` (`idClasePrecio`),
  KEY `fk_producto_categoria` (`idCategoria`),
  CONSTRAINT `fk_producto_categoria` FOREIGN KEY (`idCategoria`) REFERENCES `categoria` (`idCategoria`),
  CONSTRAINT `fk_producto_clase` FOREIGN KEY (`idClasePrecio`) REFERENCES `clase_precio` (`idClasePrecio`)
) ENGINE=InnoDB AUTO_INCREMENT=12 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `producto`
--

LOCK TABLES `producto` WRITE;
/*!40000 ALTER TABLE `producto` DISABLE KEYS */;
INSERT INTO `producto` VALUES (1,1,3,'Ray-Ban Clubmaster',5,1,3200.00,'{\"Color\": \"Carey/Dorado\", \"Marca\": \"Ray-Ban\", \"TipoAro\": \"Semi al aire\", \"Material\": \"Acetato/Metal\"}',1,NULL),(2,1,2,'Oakley Holbrook Rx',11,0,2450.00,'{\"Color\": \"Negro Mate\", \"Marca\": \"Oakley\", \"TipoAro\": \"Aro completo\", \"Material\": \"O-Matter\"}',1,NULL),(3,1,1,'Vogue Classic Slim',0,1,1100.00,'{\"Color\": \"Oro Rosa\", \"Marca\": \"Vogue\", \"TipoAro\": \"Aro completo\", \"Material\": \"Metal\"}',1,NULL),(4,2,3,'Ray-Ban Aviator Sol',4,0,3500.00,'{\"Color\": \"Dorado/Verde\", \"Marca\": \"Ray-Ban\", \"FiltroUV\": \"UV400\", \"Polarizado\": \"Sí\"}',1,NULL),(5,3,2,'Acuvue Oasys 6pz',19,0,890.00,'{\"Marca\": \"Johnson & Johnson\", \"Duracion\": \"Quincenal\", \"ContenidoCaja\": \"6 lentes\"}',1,NULL),(6,4,1,'Solución Renu 355ml',24,1,220.00,'{\"Marca\": \"Bausch + Lomb\", \"Funcion\": \"Limpieza y desinfección\", \"ContenidoML\": \"355 ml\"}',1,NULL),(7,1,2,'Carrera Vintage',0,0,1800.00,'{\"Color\": \"Negro\", \"Marca\": \"Carrera\", \"TipoAro\": \"Aro completo\", \"Material\": \"Metal\"}',0,'2026-11-28 20:21:27'),(9,1,NULL,'Liquidación pedido',0,0,0.00,NULL,1,NULL),(10,1,NULL,'Anticipo pedido',0,0,0.00,NULL,1,NULL),(11,1,NULL,'Reparación',0,0,0.00,NULL,1,NULL);
/*!40000 ALTER TABLE `producto` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `promocion`
--

DROP TABLE IF EXISTS `promocion`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `promocion` (
  `idPromocion` int NOT NULL AUTO_INCREMENT,
  `nombrePromocion` varchar(100) DEFAULT NULL,
  `tipoPromocion` varchar(20) DEFAULT NULL,
  `porcentajePromo` decimal(10,2) DEFAULT NULL,
  `fechaInicio` date DEFAULT NULL,
  `fechaFin` date DEFAULT NULL,
  `acumulable` tinyint(1) DEFAULT '0',
  PRIMARY KEY (`idPromocion`),
  CONSTRAINT `chk_valor_promocion` CHECK ((((`tipoPromocion` = _utf8mb4'Porcentaje') and (`porcentajePromo` between 0.1 and 100.00)) or ((`tipoPromocion` in (_utf8mb4'MontoFijo',_utf8mb4'Paquete')) and (`porcentajePromo` between 0.1 and 1000000.00))))
) ENGINE=InnoDB AUTO_INCREMENT=4 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `promocion`
--

LOCK TABLES `promocion` WRITE;
/*!40000 ALTER TABLE `promocion` DISABLE KEYS */;
INSERT INTO `promocion` VALUES (1,'Buen Fin Armazones','Porcentaje',20.00,'2026-11-28','2026-12-29',0),(2,'Descuento fijo lentes','MontoFijo',100.00,'2026-11-28','2026-12-29',1),(3,'Promo vencida','Porcentaje',15.00,'2026-10-20','2026-11-28',0);
/*!40000 ALTER TABLE `promocion` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `promocion_producto`
--

DROP TABLE IF EXISTS `promocion_producto`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `promocion_producto` (
  `idPromocion` int NOT NULL,
  `idProducto` int NOT NULL,
  PRIMARY KEY (`idPromocion`,`idProducto`),
  KEY `fk_pp_producto` (`idProducto`),
  CONSTRAINT `fk_pp_producto` FOREIGN KEY (`idProducto`) REFERENCES `producto` (`idProducto`) ON DELETE CASCADE,
  CONSTRAINT `fk_pp_promocion` FOREIGN KEY (`idPromocion`) REFERENCES `promocion` (`idPromocion`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `promocion_producto`
--

LOCK TABLES `promocion_producto` WRITE;
/*!40000 ALTER TABLE `promocion_producto` DISABLE KEYS */;
INSERT INTO `promocion_producto` VALUES (1,1),(1,3),(2,5);
/*!40000 ALTER TABLE `promocion_producto` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `receta`
--

DROP TABLE IF EXISTS `receta`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `receta` (
  `idReceta` int NOT NULL AUTO_INCREMENT,
  `idCliente` int NOT NULL,
  `idEmpleado` int NOT NULL,
  `distanciaPupilar` varchar(15) DEFAULT NULL,
  `fecha` date NOT NULL,
  `vigencia` date NOT NULL,
  `recetaExterna` tinyint(1) DEFAULT '0',
  `emisor` varchar(50) DEFAULT NULL,
  `esferaOD` varchar(15) DEFAULT NULL,
  `cilindroOD` varchar(15) DEFAULT NULL,
  `ejeOD` varchar(15) DEFAULT NULL,
  `adicionOD` varchar(15) DEFAULT NULL,
  `esferaOI` varchar(15) DEFAULT NULL,
  `cilindroOI` varchar(15) DEFAULT NULL,
  `ejeOI` varchar(15) DEFAULT NULL,
  `adicionOI` varchar(15) DEFAULT NULL,
  `altura` varchar(15) DEFAULT NULL,
  `tipoMica` varchar(50) DEFAULT NULL,
  `micaMinima` int DEFAULT NULL,
  `micaRecomendada` int DEFAULT NULL,
  PRIMARY KEY (`idReceta`),
  KEY `fk_receta_cliente` (`idCliente`),
  KEY `fk_receta_empleado` (`idEmpleado`),
  KEY `fk_receta_mica_minima` (`micaMinima`),
  KEY `fk_receta_mica_recomendada` (`micaRecomendada`),
  CONSTRAINT `fk_receta_cliente` FOREIGN KEY (`idCliente`) REFERENCES `cliente` (`idCliente`),
  CONSTRAINT `fk_receta_empleado` FOREIGN KEY (`idEmpleado`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_receta_mica_minima` FOREIGN KEY (`micaMinima`) REFERENCES `micas` (`IdMica`),
  CONSTRAINT `fk_receta_mica_recomendada` FOREIGN KEY (`micaRecomendada`) REFERENCES `micas` (`IdMica`)
) ENGINE=InnoDB AUTO_INCREMENT=8 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `receta`
--

LOCK TABLES `receta` WRITE;
/*!40000 ALTER TABLE `receta` DISABLE KEYS */;
INSERT INTO `receta` VALUES (1,1,4,'64 mm','2026-11-24','2027-11-24',0,NULL,'-1.75','-0.50','180',NULL,'-2.00','-0.75','175',NULL,'18 mm','Monofocal',2,3),(2,2,4,'61 mm','2026-10-20','2026-11-19',0,NULL,'+1.25','-0.50','90','+1.75','+1.50','-0.25','85','+1.75','21 mm','Progresivo',3,4),(3,3,4,'65 mm','2026-11-27','2027-11-24',1,'Hospital Regional','-5.50','-1.25','10',NULL,'-6.00','-1.50','170',NULL,'19 mm','Monofocal',3,5);
/*!40000 ALTER TABLE `receta` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `reparacion`
--

DROP TABLE IF EXISTS `reparacion`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `reparacion` (
  `folioReparacion` int NOT NULL AUTO_INCREMENT,
  `idCliente` int NOT NULL,
  `idEmpleado` int NOT NULL,
  `fechaRegistro` date NOT NULL,
  `fechaEntrega` date DEFAULT NULL,
  `descripcion` varchar(50) DEFAULT NULL,
  `estadoFalla` varchar(50) DEFAULT NULL,
  `precioEstimado` decimal(10,2) DEFAULT NULL,
  `estadoLentes` varchar(100) DEFAULT NULL,
  `reparacionExito` tinyint(1) DEFAULT NULL,
  `estado` varchar(20) NOT NULL DEFAULT 'Recibida',
  `telefono` varchar(15) DEFAULT NULL,
  `fechaEstimada` date DEFAULT NULL,
  PRIMARY KEY (`folioReparacion`),
  KEY `fk_reparacion_cliente` (`idCliente`),
  KEY `fk_reparacion_empleado` (`idEmpleado`),
  CONSTRAINT `fk_reparacion_cliente` FOREIGN KEY (`idCliente`) REFERENCES `cliente` (`idCliente`),
  CONSTRAINT `fk_reparacion_empleado` FOREIGN KEY (`idEmpleado`) REFERENCES `empleado` (`idEmpleado`)
) ENGINE=InnoDB AUTO_INCREMENT=7 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `reparacion`
--

LOCK TABLES `reparacion` WRITE;
/*!40000 ALTER TABLE `reparacion` DISABLE KEYS */;
INSERT INTO `reparacion` VALUES (1,3,2,'2026-11-26',NULL,'Armazón metálico dorado marca Carrera','Soldadura de puente nasal fracturado',180.00,'Micas rayadas por uso previo, sin plaquetas',NULL,'Recibida','2298765432','2026-12-03'),(2,1,2,'2026-11-27',NULL,'Armazón de acetato negro Hugo Boss','Cambio de tornillos y ajuste de varillas',80.00,'Buen estado general, varilla derecha suelta',NULL,'En reparación','2291457890','2026-12-04'),(3,1,2,'2026-11-27','2026-11-29','Armazón negro mate marca Ray-Ban','Soldadura de puente nasal',180.00,'Puente fracturado por caída, varilla izquierda floja',1,'Entregada','2291457890','2026-12-04'),(4,2,3,'2026-11-28',NULL,'Armazón de acetato carey marca Vogue','Cambio de tornillos y ajuste de varillas',80.00,'Tornillo de bisagra barrido, varilla derecha suelta',NULL,'Lista','2292345612','2026-12-05'),(5,4,2,'2026-11-28',NULL,'Armazón de acetato carey marca Vogue','Soldadura de puente nasal',180.00,'Puente fracturado en dos partes, sin refacción del modelo',0,'No reparable',NULL,'2026-12-05'),(6,3,2,'2026-11-29',NULL,'Armazón metálico dorado marca Carrera','Cambio de tornillos y ajuste de varillas',40.00,'Tornillo de bisagra barrido',NULL,'Recibida','2298765432','2026-12-06');
/*!40000 ALTER TABLE `reparacion` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `rol`
--

DROP TABLE IF EXISTS `rol`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `rol` (
  `idRol` int NOT NULL AUTO_INCREMENT,
  `nombreRol` varchar(30) NOT NULL,
  `descripcion` varchar(255) DEFAULT NULL,
  PRIMARY KEY (`idRol`)
) ENGINE=InnoDB AUTO_INCREMENT=5 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `rol`
--

LOCK TABLES `rol` WRITE;
/*!40000 ALTER TABLE `rol` DISABLE KEYS */;
INSERT INTO `rol` VALUES (1,'Encargado','Administrador general de la óptica, cortes, precios y personal'),(2,'Vendedor','Atención en mostrador, cotizaciones, ventas, pedidos y caja'),(3,'Optometrista','Realización de exámenes visuales y emisión de recetas'),(4,'Laboratorista','Tallado, biselado, montaje de micas y control de calidad');
/*!40000 ALTER TABLE `rol` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `ticket`
--

DROP TABLE IF EXISTS `ticket`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `ticket` (
  `idTicket` int NOT NULL AUTO_INCREMENT,
  `folioVenta` int NOT NULL,
  PRIMARY KEY (`idTicket`),
  KEY `fk_ticket_venta` (`folioVenta`),
  CONSTRAINT `fk_ticket_venta` FOREIGN KEY (`folioVenta`) REFERENCES `venta` (`folioVenta`)
) ENGINE=InnoDB AUTO_INCREMENT=6 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `ticket`
--

LOCK TABLES `ticket` WRITE;
/*!40000 ALTER TABLE `ticket` DISABLE KEYS */;
INSERT INTO `ticket` VALUES (1,3),(2,5),(3,10);
/*!40000 ALTER TABLE `ticket` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `venta`
--

DROP TABLE IF EXISTS `venta`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `venta` (
  `folioVenta` int NOT NULL AUTO_INCREMENT,
  `idCajaTurno` int DEFAULT NULL,
  `idPedido` int DEFAULT NULL,
  `idCliente` int NOT NULL,
  `idEmpleado` int NOT NULL,
  `idProducto` int NOT NULL,
  `fecha` date NOT NULL,
  `formaPago` varchar(20) NOT NULL,
  `total` decimal(10,2) NOT NULL,
  `estado` varchar(20) NOT NULL DEFAULT 'Activa',
  `cantidad` int NOT NULL DEFAULT '1',
  `descuento` decimal(10,2) NOT NULL DEFAULT '0.00',
  `efectivoRecibido` decimal(10,2) DEFAULT NULL,
  `cambio` decimal(10,2) DEFAULT NULL,
  `creditoExamenUsado` tinyint(1) NOT NULL DEFAULT '0',
  `precio_venta` decimal(10,2) DEFAULT NULL,
  `motivo_cancelacion` varchar(255) DEFAULT NULL,
  `fecha_cancelacion` datetime DEFAULT NULL,
  `ExamenComprado` tinyint(1) DEFAULT '0',
  PRIMARY KEY (`folioVenta`),
  KEY `fk_venta_cliente` (`idCliente`),
  KEY `fk_venta_empleado` (`idEmpleado`),
  KEY `fk_venta_producto` (`idProducto`),
  KEY `fk_venta_caja` (`idCajaTurno`),
  KEY `fk_venta_pedido` (`idPedido`),
  CONSTRAINT `fk_venta_caja` FOREIGN KEY (`idCajaTurno`) REFERENCES `cajaturno` (`idCajaTurno`),
  CONSTRAINT `fk_venta_cliente` FOREIGN KEY (`idCliente`) REFERENCES `cliente` (`idCliente`),
  CONSTRAINT `fk_venta_empleado` FOREIGN KEY (`idEmpleado`) REFERENCES `empleado` (`idEmpleado`),
  CONSTRAINT `fk_venta_pedido` FOREIGN KEY (`idPedido`) REFERENCES `pedido` (`folioPedido`),
  CONSTRAINT `fk_venta_producto` FOREIGN KEY (`idProducto`) REFERENCES `producto` (`idProducto`)
) ENGINE=InnoDB AUTO_INCREMENT=21 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `venta`
--

LOCK TABLES `venta` WRITE;
/*!40000 ALTER TABLE `venta` DISABLE KEYS */;
INSERT INTO `venta` VALUES (1,2,1,1,2,10,'2026-11-28','Efectivo',920.00,'Activa',1,0.00,920.00,0.00,0,NULL,NULL,NULL,0),(2,1,2,1,2,10,'2026-11-29','Tarjeta',2300.00,'Activa',1,0.00,NULL,NULL,0,NULL,NULL,NULL,0),(3,1,NULL,2,3,1,'2026-11-29','Efectivo',3200.00,'Activa',1,0.00,3500.00,300.00,0,NULL,NULL,NULL,0),(4,1,NULL,3,2,2,'2026-11-29','Combinado',2450.00,'Activa',1,0.00,NULL,NULL,0,NULL,NULL,NULL,0),(5,1,NULL,1,2,5,'2026-11-29','Efectivo',890.00,'Activa',1,0.00,890.00,0.00,0,NULL,NULL,NULL,0),(6,2,NULL,2,3,4,'2026-11-28','Efectivo',3500.00,'Cancelada',1,0.00,3500.00,0.00,0,NULL,'Cliente se arrepintió de la compra.','2026-11-28 20:21:27',0),(7,1,NULL,4,2,10,'2026-11-29','Efectivo',250.00,'Activa',1,0.00,250.00,0.00,0,NULL,NULL,NULL,1),(8,2,4,3,2,10,'2026-11-24','Efectivo',3400.00,'Activa',1,0.00,3400.00,0.00,0,NULL,NULL,NULL,0),(9,2,3,2,3,10,'2026-11-24','Tarjeta',1020.00,'Activa',1,0.00,NULL,NULL,0,NULL,NULL,NULL,0),(10,1,NULL,1,2,11,'2026-11-29','Efectivo',180.00,'Activa',1,0.00,180.00,0.00,0,NULL,NULL,NULL,0);
/*!40000 ALTER TABLE `venta` ENABLE KEYS */;
UNLOCK TABLES;
/*!40103 SET TIME_ZONE=@OLD_TIME_ZONE */;

/*!40101 SET SQL_MODE=@OLD_SQL_MODE */;
/*!40014 SET FOREIGN_KEY_CHECKS=@OLD_FOREIGN_KEY_CHECKS */;
/*!40014 SET UNIQUE_CHECKS=@OLD_UNIQUE_CHECKS */;
/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
/*!40111 SET SQL_NOTES=@OLD_SQL_NOTES */;

-- Dump completed on 2026-11-29 20:21:51
