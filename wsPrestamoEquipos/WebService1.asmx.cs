using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Services;
using System.Data.SqlClient;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Diagnostics;
using System.Data;



namespace wsPrestamoEquipos
{
    [WebService(Namespace = "http://tempuri.org/")]
    [WebServiceBinding(ConformsTo = WsiProfiles.BasicProfile1_1)]
    [System.ComponentModel.ToolboxItem(false)]
    public class WebService1 : System.Web.Services.WebService
    {
        // 🔥 TU CONNECTION STRING (NO TOCADO)
        string connectionString = @"workstation id=app_UDL.mssql.somee.com;packet size=4096;user id=JulioR518_SQLLogin_1;pwd=K1c82Jv8;data source=app_UDL.mssql.somee.com;persist security info=False;initial catalog=app_UDL;TrustServerCertificate=True";

        [WebMethod]
        public string HelloWorld()
        {
            return "Hello World";
        }



        // Inician funciones para agregar Equipos 


        [WebMethod]
        public string ObtenerSiguienteNoEquipo(string token)
        {
            var serializer = new JavaScriptSerializer();

            string mensaje = ""; // no requiere parámetros adicionales
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            try
            {
                int siguienteNoEquipo = 1;

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    string query = "SELECT ISNULL(MAX(CAST(no_equipo AS INT)), 0) + 1 FROM equipos";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        object result = cmd.ExecuteScalar();
                        siguienteNoEquipo = Convert.ToInt32(result);
                    }
                }

                return serializer.Serialize(new
                {
                    success = true,
                    no_equipo = siguienteNoEquipo
                });
            }
            catch (Exception ex)
            {
                return serializer.Serialize(new
                {
                    success = false,
                    error = ex.Message
                });
            }
        }






        [WebMethod]
        public string RegistrarNuevoEquipo(
            string no_equipo,
            string etq_equipo,
            string modelo,
            string no_serie,
            string id_status,
            string correo,
            string token)
        {
            string mensaje = "" + no_equipo + etq_equipo + modelo + no_serie + id_status + correo;
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            // 🛑 ALERTA 1: etiqueta vacía (SE MANTIENE)
            if (string.IsNullOrWhiteSpace(etq_equipo))
            {
                return "{\"success\": false, \"error\": \"etq_equipo_vacio\"}";
            }

            try
            {
                int nuevoIdEquipo = 0;
                int statusAInsertar = (id_status == "3") ? 5 : Convert.ToInt32(id_status);
                bool etiquetaRepetida = false; // 👈 NUEVO (solo aviso)

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    // ❌ no_equipo repetido (NO SE TOCA)
                    string validarNoEquipo = "SELECT COUNT(*) FROM equipos WHERE no_equipo = @no_equipo";
                    using (SqlCommand cmdEq = new SqlCommand(validarNoEquipo, conn))
                    {
                        cmdEq.Parameters.AddWithValue("@no_equipo", no_equipo);
                        if (Convert.ToInt32(cmdEq.ExecuteScalar()) > 0)
                        {
                            return "{\"success\": false, \"error\": \"no_equipo_repetido\"}";
                        }
                    }

                    // ⚠️ etq_equipo repetido (AVISA, PERO DEJA PASAR)
                    string validarEtiqueta = "SELECT COUNT(*) FROM equipos WHERE etq_equipo = @etq_equipo";
                    using (SqlCommand cmdEtq = new SqlCommand(validarEtiqueta, conn))
                    {
                        cmdEtq.Parameters.AddWithValue("@etq_equipo", etq_equipo);
                        if (Convert.ToInt32(cmdEtq.ExecuteScalar()) > 0)
                        {
                            etiquetaRepetida = true; // 👈 solo marcamos
                        }
                    }

                    // ❌ no_serie repetido (NO SE TOCA)
                    string validarNoSerie = "SELECT COUNT(*) FROM equipos WHERE no_serie = @no_serie";
                    using (SqlCommand cmdSer = new SqlCommand(validarNoSerie, conn))
                    {
                        cmdSer.Parameters.AddWithValue("@no_serie", no_serie);
                        if (Convert.ToInt32(cmdSer.ExecuteScalar()) > 0)
                        {
                            return "{\"success\": false, \"error\": \"no_serie_repetido\"}";
                        }
                    }

                    // 🔥 INSERT (SIN CAMBIOS)
                    string insertEquipo = @"
                INSERT INTO equipos (no_equipo, etq_equipo, modelo, no_serie, id_status) 
                VALUES (@no_equipo, @etq_equipo, @modelo, @no_serie, @id_status);
                SELECT SCOPE_IDENTITY();";

                    using (SqlCommand cmd = new SqlCommand(insertEquipo, conn))
                    {
                        cmd.Parameters.AddWithValue("@no_equipo", no_equipo);
                        cmd.Parameters.AddWithValue("@etq_equipo", etq_equipo);
                        cmd.Parameters.AddWithValue("@modelo", modelo);
                        cmd.Parameters.AddWithValue("@no_serie", no_serie);
                        cmd.Parameters.AddWithValue("@id_status", statusAInsertar);

                        object result = cmd.ExecuteScalar();
                        if (result != null)
                            nuevoIdEquipo = Convert.ToInt32(result);
                        else
                            return "{\"success\": false, \"error\": \"No se pudo obtener id_equipo.\"}";
                    }

                    // 🔎 id_admin (NO SE TOCA)
                    string idAdmin = "";
                    string queryAdmin = "SELECT id_admin FROM administrador WHERE correo = @correo";
                    using (SqlCommand cmd = new SqlCommand(queryAdmin, conn))
                    {
                        cmd.Parameters.AddWithValue("@correo", correo);
                        object adminResult = cmd.ExecuteScalar();
                        if (adminResult != null)
                            idAdmin = adminResult.ToString();
                    }

                    if (string.IsNullOrEmpty(idAdmin))
                        return "{\"success\": false, \"error\": \"No se pudo obtener id_admin de la sesión.\"}";

                    // 📜 Actividades (NO SE TOCAN)
                    if (id_status == "3")
                    {
                        InsertarActividad(conn, nuevoIdEquipo, idAdmin, 3);
                        InsertarActividad(conn, nuevoIdEquipo, idAdmin, 5);
                    }
                    else if (id_status == "1")
                    {
                        InsertarActividad(conn, nuevoIdEquipo, idAdmin, 3);
                        InsertarActividad(conn, nuevoIdEquipo, idAdmin, 1);
                    }
                }

                // ✅ RESPUESTA FINAL (con aviso opcional)
                if (etiquetaRepetida)
                {
                    return "{\"success\": true, \"warning\": \"etq_equipo_repetido\", \"id_equipo\": \"" + nuevoIdEquipo + "\"}";
                }

                return "{\"success\": true, \"id_equipo\": \"" + nuevoIdEquipo + "\"}";
            }
            catch (Exception ex)
            {
                return "{\"success\": false, \"error\": \"" + ex.Message.Replace("\"", "'") + "\"}";
            }
        }





        private void InsertarActividad(SqlConnection conn, int id_equipo, string id_admin, int id_tipo_actividad)
        {
            string insertActividad = @"INSERT INTO actividadequipo (id_equipo, id_admin, id_tipo_actividad, fecha_Prestamo, horaPrestamo) 
                       VALUES (@id_equipo, @id_admin, @id_tipo_actividad, @fecha, @hora)";
            using (SqlCommand cmd = new SqlCommand(insertActividad, conn))
            {
                cmd.Parameters.AddWithValue("@id_equipo", id_equipo);
                cmd.Parameters.AddWithValue("@id_admin", id_admin);
                cmd.Parameters.AddWithValue("@id_tipo_actividad", id_tipo_actividad);
                cmd.Parameters.AddWithValue("@fecha", DateTime.Now.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@hora", DateTime.Now.ToString("HH:mm:ss"));
                cmd.ExecuteNonQuery();
            }
        }



        [WebMethod]
        public string MuestraOpcionesStatus(string token)
        {
            string mensaje = "";
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            try
            {
                List<Dictionary<string, string>> opciones = new List<Dictionary<string, string>>();

                using (SqlConnection onBaseDatos = new SqlConnection(connectionString))
                {
                    onBaseDatos.Open();
                    // Modificamos la consulta para filtrar solo los status 1 y 3
                    string consulta = "SELECT id_status, name_status FROM estatusequipo WHERE id_status IN (1, 3)";

                    using (SqlCommand cmd = new SqlCommand(consulta, onBaseDatos))
                    {
                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                var opcion = new Dictionary<string, string>();
                                opcion["id"] = reader["id_status"].ToString();
                                opcion["name"] = reader["name_status"].ToString();
                                opciones.Add(opcion);
                            }
                        }
                    }
                }

                return new JavaScriptSerializer().Serialize(opciones);
            }
            catch (Exception ex)
            {
                // En caso de error, devolvemos un array vacío
                return "[]";
            }
        }



        // Terminan funciones para  agregar Equipos










        // Comienzan funciones para prestamo de equipos.


        [WebMethod]
        public string ObtenerEquipos(string token)
        {
            var equipos = new List<object>();
            string mensaje = "";

            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                try
                {
                    conn.Open();
                    string query = "SELECT id_equipo, no_equipo, etq_equipo, modelo, no_serie, id_status FROM equipos WHERE id_status = 5";
                    SqlCommand cmd = new SqlCommand(query, conn);
                    SqlDataReader reader = cmd.ExecuteReader();

                    while (reader.Read())
                    {
                        equipos.Add(new
                        {
                            id_equipo = reader["id_equipo"],
                            no_equipo = reader["no_equipo"],
                            etq_equipo = reader["etq_equipo"],
                            modelo = reader["modelo"],
                            no_serie = reader["no_serie"],
                            id_status = reader["id_status"]
                        });
                    }
                }
                catch (Exception ex)
                {
                    return new JavaScriptSerializer().Serialize(new { error = ex.Message });
                }
            }

            return new JavaScriptSerializer().Serialize(equipos);
        }


        [WebMethod]
        public string ObtenerDatosAlumno(string matricula, string id_equipo, string token)
        {
            var serializer = new JavaScriptSerializer();

            // 🔐 Mensaje: matricula + id_equipo (para que el token también lo amarre)
            string mensaje = "" + matricula + id_equipo;

            if (!ValidarToken(token, mensaje))
            {
                return serializer.Serialize(new
                {
                    success = false,
                    error = "Token inválido o no autorizado."
                });
            }

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                try
                {
                    conn.Open();

                    string query = @"
                SELECT id_alumno, nombre, matricula, grupo, imagen, status_alumno, block_Al, asig_eq
                FROM alumnos
                WHERE matricula = @matricula";

                    SqlCommand cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@matricula", matricula);

                    SqlDataReader reader = cmd.ExecuteReader();

                    if (!reader.Read())
                    {
                        return serializer.Serialize(new
                        {
                            success = false,
                            error = "Alumno no encontrado."
                        });
                    }

                    int idAlumno = Convert.ToInt32(reader["id_alumno"]);
                    string nombre = reader["nombre"].ToString();

                    int blockAl = reader["block_Al"] == DBNull.Value ? 0 : Convert.ToInt32(reader["block_Al"]);
                    int? asigEq = reader["asig_eq"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["asig_eq"]);

                    string matriculaDb = reader["matricula"].ToString();
                    string grupo = reader["grupo"].ToString();
                    string imagen = reader["imagen"].ToString();
                    int statusAlumno = Convert.ToInt32(reader["status_alumno"]);

                    reader.Close();

                    // ===============================
                    // 🔴 EXCEPCIÓN 1: BLOQUEADO
                    // ===============================
                    if (blockAl == 1)
                    {
                        string qBlock = @"
                    SELECT TOP 1 fe_desbloc
                    FROM BlockAlumnos
                    WHERE id_alumno = @id_alumno
                    ORDER BY fe_bloq DESC, ho_block DESC";

                        SqlCommand cmdBlock = new SqlCommand(qBlock, conn);
                        cmdBlock.Parameters.AddWithValue("@id_alumno", idAlumno);

                        object feDesblocObj = cmdBlock.ExecuteScalar();

                        string feDesbloc = feDesblocObj != null
                            ? Convert.ToDateTime(feDesblocObj).ToString("yyyy-MM-dd")
                            : "";

                        return serializer.Serialize(new
                        {
                            success = false,
                            bloqueado = true,
                            nombre = nombre,
                            fe_desbloc = feDesbloc
                        });
                    }




                    // ===============================
                    // 🔵 EXCEPCIÓN 2: ASIGNADO (SOLO si NO coincide con el equipo seleccionado)
                    // ===============================
                    int idEquipoSeleccionado = 0;
                    int.TryParse((id_equipo ?? "").Trim(), out idEquipoSeleccionado);

                    if (asigEq.HasValue && asigEq.Value != idEquipoSeleccionado)
                    {
                        string qEquipo = @"
                    SELECT etq_equipo
                    FROM equipos
                    WHERE id_equipo = @id_equipo";

                        SqlCommand cmdEq = new SqlCommand(qEquipo, conn);
                        cmdEq.Parameters.AddWithValue("@id_equipo", asigEq.Value);

                        object etqObj = cmdEq.ExecuteScalar();
                        string etqEquipo = etqObj != null ? etqObj.ToString() : "";

                        return serializer.Serialize(new
                        {
                            success = false,
                            asignado = true,
                            nombre = nombre,
                            etq_equipo = etqEquipo
                        });
                    }

                    // ===============================
                    // 🟣 EXCEPCIÓN 3: EQUIPO YA ASIGNADO A OTRO ALUMNO
                    // ===============================
                    string qEquipoOcupado = @"
                    SELECT TOP 1 nombre
                    FROM alumnos
                    WHERE asig_eq = @id_equipo
                      AND matricula <> @matricula";

                    SqlCommand cmdEquipoOcupado = new SqlCommand(qEquipoOcupado, conn);
                    cmdEquipoOcupado.Parameters.AddWithValue("@id_equipo", idEquipoSeleccionado);
                    cmdEquipoOcupado.Parameters.AddWithValue("@matricula", matricula);

                    object alumnoOcupando = cmdEquipoOcupado.ExecuteScalar();

                    if (alumnoOcupando != null)
                    {
                        return serializer.Serialize(new
                        {
                            success = false,
                            equipo_ocupado = true,
                            nombre = alumnoOcupando.ToString()
                        });
                    }

                
                    return serializer.Serialize(new
                    {
                        success = true,
                        nombre = nombre,
                        matricula = matriculaDb,
                        grupo = grupo,
                        imagen = imagen,
                        status_alumno = statusAlumno
                    });
                }
                catch (Exception ex)
                {
                    return serializer.Serialize(new
                    {
                        success = false,
                        error = ex.Message
                    });
                }
            }
        }





        [WebMethod]
        public string PrestamoDeEquipo(string idEquipo, string matricula, string idAdmin, string token)
        {
            var serializer = new JavaScriptSerializer();
            string mensaje = "" + idEquipo + matricula + idAdmin;

            if (!ValidarToken(token, mensaje))
            {
                return serializer.Serialize(new { error = "Token inválido o no autorizado." });
            }

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();
                SqlTransaction transaction = conn.BeginTransaction();

                try
                {
                    // 1. Obtener id_alumno y status_alumno
                    string getAlumnoQuery = "SELECT id_alumno, status_alumno FROM alumnos WHERE matricula = @matricula";
                    SqlCommand getAlumnoCmd = new SqlCommand(getAlumnoQuery, conn, transaction);
                    getAlumnoCmd.Parameters.AddWithValue("@matricula", matricula);

                    using (SqlDataReader reader = getAlumnoCmd.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            reader.Close();
                            transaction.Rollback();
                            return serializer.Serialize(new { error = "Alumno no encontrado con la matrícula proporcionada." });
                        }

                        if (Convert.ToInt32(reader["status_alumno"]) == 0)
                        {
                            reader.Close();
                            transaction.Rollback();
                            return serializer.Serialize(new { error = "El usuario ya no está inscrito." });
                        }

                        var idAlumno = reader["id_alumno"];
                        reader.Close();

                        // 2. Verificar actividad pendiente del alumno
                        string lastActivityQuery = @"SELECT TOP 1 id_tipo_actividad FROM actividadequipo 
                                            WHERE id_alumno = @id_alumno ORDER BY fecha_Prestamo DESC, horaPrestamo DESC;";
                        SqlCommand lastActivityCmd = new SqlCommand(lastActivityQuery, conn, transaction);
                        lastActivityCmd.Parameters.AddWithValue("@id_alumno", idAlumno);
                        var lastActivity = lastActivityCmd.ExecuteScalar();

                        if (lastActivity != null && Convert.ToInt32(lastActivity) == 4)
                        {
                            transaction.Rollback();
                            return serializer.Serialize(new { error = "El alumno ya tiene un equipo prestado. Debe devolverlo antes de solicitar otro." });
                        }

                        // 3. Verificar estatus del equipo (Blindaje contra doble préstamo)
                        string getEquipoQuery = "SELECT id_status FROM equipos WHERE id_equipo = @id_equipo";
                        SqlCommand getEquipoCmd = new SqlCommand(getEquipoQuery, conn, transaction);
                        getEquipoCmd.Parameters.AddWithValue("@id_equipo", idEquipo);
                        var statusEquipo = getEquipoCmd.ExecuteScalar();

                        if (statusEquipo == null)
                        {
                            transaction.Rollback();
                            return serializer.Serialize(new { error = "No se encontró el equipo." });
                        }
                        if (Convert.ToInt32(statusEquipo) == 4)
                        {
                            transaction.Rollback();
                            return serializer.Serialize(new { error = "El equipo ya se encuentra ocupado." });
                        }

                        // 4. Registrar préstamo y actualizar equipo
                        TimeZoneInfo cdmxZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time (Mexico)");
                        DateTime horaCdmx = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, cdmxZone);

                        string insertQuery = @"INSERT INTO actividadequipo (id_equipo, id_alumno, id_admin, id_tipo_actividad, fecha_Prestamo, horaPrestamo) 
                                      VALUES (@id_equipo, @id_alumno, @id_admin, 4, @fecha, @hora)";
                        SqlCommand insertCmd = new SqlCommand(insertQuery, conn, transaction);
                        insertCmd.Parameters.AddWithValue("@id_equipo", idEquipo);
                        insertCmd.Parameters.AddWithValue("@id_alumno", idAlumno);
                        insertCmd.Parameters.AddWithValue("@id_admin", idAdmin);
                        insertCmd.Parameters.AddWithValue("@fecha", horaCdmx.Date);
                        insertCmd.Parameters.AddWithValue("@hora", horaCdmx.TimeOfDay);
                        insertCmd.ExecuteNonQuery();

                        string updateEquipoQuery = "UPDATE equipos SET id_status = 4 WHERE id_equipo = @id_equipo";
                        SqlCommand updateCmd = new SqlCommand(updateEquipoQuery, conn, transaction);
                        updateCmd.Parameters.AddWithValue("@id_equipo", idEquipo);
                        updateCmd.ExecuteNonQuery();

                        transaction.Commit();
                        return serializer.Serialize(new { success = true });
                    }
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    return serializer.Serialize(new { error = ex.Message });
                }
            }
        }

        // Insertar nuevo préstamo
        /* string insertQuery = @"INSERT INTO actividadequipo 
         (id_equipo, id_alumno, id_admin, id_tipo_actividad, fecha_Prestamo, horaPrestamo) 
         VALUES (@id_equipo, @id_alumno, @id_admin, @id_tipo_actividad, @fecha, @hora)";
         SqlCommand insertCmd = new SqlCommand(insertQuery, conn);
         insertCmd.Parameters.AddWithValue("@id_equipo", idEquipo);
         insertCmd.Parameters.AddWithValue("@id_alumno", idAlumno);
         insertCmd.Parameters.AddWithValue("@id_admin", idAdmin);
         insertCmd.Parameters.AddWithValue("@id_tipo_actividad", 4); // Prestamo
         insertCmd.Parameters.AddWithValue("@fecha", DateTime.Now.ToString("yyyy-MM-dd"));
         insertCmd.Parameters.AddWithValue("@hora", DateTime.Now.ToString("HH:mm:ss"));
         int rowsAffected = insertCmd.ExecuteNonQuery();*/



        // Terminan funciones para prestamo de equipos


        //Comienzan funciones para devoucion

        [WebMethod]
        public string AlumnosConEquiposAsignados(string token)
        {
            var serializer = new JavaScriptSerializer();
            var alumnosAsignados = new List<object>();

            string mensaje = "";
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                try
                {
                    conn.Open();
                    string query = @"
                        SELECT 
                            ae.id_actEquipo,
                            ae.id_equipo,
                            e.no_equipo,
                            e.etq_equipo,
                            ae.id_alumno,
                            ae.fecha_Prestamo,
                            ae.horaPrestamo,
                            a.nombre,
                            a.matricula,
                            a.grupo,
                            a.imagen
                        FROM equipos e
                        JOIN actividadequipo ae ON ae.id_equipo = e.id_equipo
                        JOIN alumnos a ON ae.id_alumno = a.id_alumno
                        WHERE e.id_status = 4
                          AND ae.id_tipo_actividad = 4
                          AND ae.id_actEquipo = (
                              SELECT TOP 1 ae2.id_actEquipo
                              FROM actividadequipo ae2
                              WHERE ae2.id_equipo = e.id_equipo
                                AND ae2.id_tipo_actividad = 4
                              ORDER BY ae2.fecha_Prestamo DESC, ae2.horaPrestamo DESC, ae2.id_actEquipo DESC
                          )
                        ";

                    SqlCommand cmd = new SqlCommand(query, conn);
                    SqlDataReader reader = cmd.ExecuteReader();

                    while (reader.Read())
                    {
                        string rutaImagen = reader["imagen"] != DBNull.Value ? reader["imagen"].ToString() : "";

                        if (string.IsNullOrEmpty(rutaImagen))
                        {
                            rutaImagen = "assets/img/Leo1.png";
                        }

                        alumnosAsignados.Add(new
                        {
                            id_actEquipo = reader["id_actEquipo"],
                            id_equipo = reader["id_equipo"],
                            no_equipo = reader["no_equipo"],
                            etq_equipo = reader["etq_equipo"],
                            id_alumno = reader["id_alumno"],
                            fecha_Prestamo = Convert.ToDateTime(reader["fecha_Prestamo"]).ToString("yyyy-MM-dd"),
                            horaPrestamo = reader["horaPrestamo"].ToString(),
                            nombre = reader["nombre"].ToString(),
                            matricula = reader["matricula"].ToString(),
                            grupo = reader["grupo"].ToString(),
                            imagen = rutaImagen
                        });
                    }
                }
                catch (Exception ex)
                {
                    return serializer.Serialize(new { error = ex.Message });
                }
            }

            return serializer.Serialize(alumnosAsignados);
        }


        [WebMethod]
        public string ObtenerDatosCompletosPorMatricula(string matricula, string correo, string token)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> datos = new Dictionary<string, object>();

            if (string.IsNullOrWhiteSpace(matricula) ||
                !System.Text.RegularExpressions.Regex.IsMatch(matricula, @"^[0-9]{6}$"))
                return serializer.Serialize(new { error = "Formato de matrícula inválido" });

            if (string.IsNullOrWhiteSpace(correo))
                return serializer.Serialize(new { error = "Correo del administrador no proporcionado" });

            string mensaje = matricula + correo;

            if (!ValidarToken(token, mensaje))
                return serializer.Serialize(new { error = "Token inválido o no autorizado" });

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();

                SqlCommand cmdAlumno = new SqlCommand(
                    "SELECT id_alumno, nombre, matricula, grupo, imagen FROM alumnos WHERE matricula=@matricula",
                    conn
                );
                cmdAlumno.Parameters.AddWithValue("@matricula", matricula);

                using (SqlDataReader rd = cmdAlumno.ExecuteReader())
                {
                    if (!rd.Read())
                        return serializer.Serialize(new { error = "Alumno no encontrado" });

                    datos["id_alumno"] = rd["id_alumno"].ToString();
                    datos["nombre"] = rd["nombre"].ToString();
                    datos["matricula"] = rd["matricula"].ToString();
                    datos["grupo"] = rd["grupo"].ToString();
                    datos["imagen"] = rd["imagen"].ToString();
                }

                // 🔥 CORRECCIÓN REAL (SIN ae.)
                SqlCommand cmdAct = new SqlCommand(@"
            SELECT TOP 1 id_equipo
            FROM actividadequipo
            WHERE id_alumno=@id_alumno
              AND id_tipo_actividad=4
            ORDER BY fecha_Prestamo DESC, horaPrestamo DESC
        ", conn);

                cmdAct.Parameters.AddWithValue("@id_alumno", datos["id_alumno"]);

                object idEquipoObj = cmdAct.ExecuteScalar();

                if (idEquipoObj == null)
                {
                    datos["id_equipo"] = "";
                    datos["no_equipo"] = "N/A";
                    datos["etq_equipo"] = "N/A";
                }
                else
                {
                    string idEquipo = idEquipoObj.ToString();
                    datos["id_equipo"] = idEquipo;

                    SqlCommand cmdEq = new SqlCommand(
                        "SELECT no_equipo, etq_equipo FROM equipos WHERE id_equipo=@id_equipo",
                        conn
                    );
                    cmdEq.Parameters.AddWithValue("@id_equipo", idEquipo);

                    using (SqlDataReader rdEq = cmdEq.ExecuteReader())
                    {
                        if (rdEq.Read())
                        {
                            datos["no_equipo"] = rdEq["no_equipo"].ToString();
                            datos["etq_equipo"] = rdEq["etq_equipo"].ToString();
                        }
                        else
                        {
                            datos["no_equipo"] = "N/A";
                            datos["etq_equipo"] = "N/A";
                        }
                    }
                }

                SqlCommand cmdAdmin = new SqlCommand(
                    "SELECT id_admin, nombre FROM administrador WHERE correo=@correo",
                    conn
                );
                cmdAdmin.Parameters.AddWithValue("@correo", correo);

                using (SqlDataReader rdAdmin = cmdAdmin.ExecuteReader())
                {
                    if (rdAdmin.Read())
                    {
                        datos["id_admin"] = rdAdmin["id_admin"].ToString();
                        datos["admin_nombre"] = rdAdmin["nombre"].ToString();
                    }
                    else
                    {
                        datos["id_admin"] = "";
                        datos["admin_nombre"] = "Admin";
                    }
                }
            }

            return serializer.Serialize(datos);
        }


        [WebMethod]
        public string IngresarRegistroDevolucion(string idAdmin, string idAlumno, string idEquipo, string token)
        {
            var serializer = new JavaScriptSerializer();
            var result = new Dictionary<string, object>();

            string mensaje = "" + idAdmin + idAlumno + idEquipo;

            if (!ValidarToken(token, mensaje))
            {
                return serializer.Serialize(new { error = "Token inválido o no autorizado" });
            }

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                try
                {
                    conn.Open();

                    string insertQuery = @"
                INSERT INTO actividadequipo 
                (id_equipo, id_alumno, id_admin, id_tipo_actividad, fecha_Prestamo, horaPrestamo)
                VALUES 
                (@idEquipo, @idAlumno, @idAdmin, 5, CONVERT(date, GETDATE()), CONVERT(time, GETDATE()))
            ";

                    SqlCommand insertCmd = new SqlCommand(insertQuery, conn);
                    insertCmd.Parameters.AddWithValue("@idEquipo", idEquipo);
                    insertCmd.Parameters.AddWithValue("@idAlumno", idAlumno);
                    insertCmd.Parameters.AddWithValue("@idAdmin", idAdmin);

                    insertCmd.ExecuteNonQuery();

                    string updateQuery = "UPDATE equipos SET id_status = 5 WHERE id_equipo = @idEquipo";
                    SqlCommand updateCmd = new SqlCommand(updateQuery, conn);
                    updateCmd.Parameters.AddWithValue("@idEquipo", idEquipo);

                    updateCmd.ExecuteNonQuery();

                    result["success"] = "Registro de devolución exitoso.";
                }
                catch (Exception ex)
                {
                    result["error"] = ex.Message;
                }
            }

            return serializer.Serialize(result);
        }

        //Terminan funciones para devolucion



        //FUNCIONES PARA GRAFICAS


          [WebMethod]
          public string generarDatosParaGraficas(string token)
          {
              //string connectionString = "Server=localhost;Port=3306;Database=appudl;User Id=root;Password=;";
              Dictionary<string, int> resultados = new Dictionary<string, int>
            {
                { "prestados", 0 },
                { "disponibles", 0 },
                { "reparacion", 0 },
                { "baja", 0 }
            };

              string mensaje = "";
              if (!ValidarToken(token, mensaje))
              {
                  return "error = Token inválido o no autorizado.";
              }


              using (SqlConnection conn = new SqlConnection(connectionString))
              {
                  conn.Open();
                  string query = "SELECT id_status, COUNT(*) AS cantidad FROM equipos GROUP BY id_status";
                  using (SqlCommand cmd = new SqlCommand(query, conn))
                  using (SqlDataReader reader = cmd.ExecuteReader())
                  {
                      while (reader.Read())
                      {
                          int status = Convert.ToInt32(reader["id_status"]);
                          int cantidad = Convert.ToInt32(reader["cantidad"]);

                          switch (status)
                          {
                              case 4: resultados["prestados"] = cantidad; break;
                              case 5: resultados["disponibles"] = cantidad; break;
                              case 1: resultados["reparacion"] = cantidad; break;
                              case 2: resultados["baja"] = cantidad; break;
                          }
                      }
                  }
              }

              // Serializa el diccionario como JSON string
              var serializer = new System.Web.Script.Serialization.JavaScriptSerializer();
              return serializer.Serialize(resultados);
          }



          [WebMethod]
          public string tiempoUsoEquipos(string token)
          {
              Debug.WriteLine("=== tiempoUsoEquipos() — INICIO ===");

              List<Dictionary<string, object>> resultado = new List<Dictionary<string, object>>();
              string mensaje = "";

              if (!ValidarToken(token, mensaje))
                  return "error = Token inválido o no autorizado.";

              DateTime hoy = DateTime.Now;
              DateTime inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
              DateTime finMes = inicioMes.AddMonths(1).AddDays(-1);

              Dictionary<string, List<Dictionary<string, string>>> actividadesPorEquipo =
                  new Dictionary<string, List<Dictionary<string, string>>>();

              Dictionary<string, int> ultimoEventoReal = new Dictionary<string, int>();
              Dictionary<string, string> seriePorEquipo = new Dictionary<string, string>();

              using (SqlConnection conn = new SqlConnection(connectionString))
              {
                  conn.Open();

                  string query = @"
        SELECT 
            ae.id_equipo,
            ae.id_tipo_actividad,
            ae.fecha_Prestamo,
            ae.horaPrestamo,
            e.no_equipo,
            e.no_serie,
            a.nombre
        FROM actividadequipo ae
        JOIN equipos e ON ae.id_equipo = e.id_equipo
        LEFT JOIN alumnos a ON ae.id_alumno = a.id_alumno
        WHERE ae.fecha_Prestamo BETWEEN @inicio AND @fin
        ORDER BY ae.id_equipo, ae.fecha_Prestamo, ae.horaPrestamo";

                  SqlCommand cmd = new SqlCommand(query, conn);
                  cmd.Parameters.AddWithValue("@inicio", inicioMes);
                  cmd.Parameters.AddWithValue("@fin", finMes);

                  SqlDataReader reader = cmd.ExecuteReader();

                  while (reader.Read())
                  {
                      string noEquipo = reader["no_equipo"].ToString();
                      string noSerie = reader["no_serie"].ToString();

                      if (!seriePorEquipo.ContainsKey(noEquipo))
                          seriePorEquipo[noEquipo] = noSerie;

                      if (!actividadesPorEquipo.ContainsKey(noEquipo))
                          actividadesPorEquipo[noEquipo] = new List<Dictionary<string, string>>();

                      actividadesPorEquipo[noEquipo].Add(new Dictionary<string, string> {
                { "tipo", reader["id_tipo_actividad"].ToString() },
                { "fecha", Convert.ToDateTime(reader["fecha_Prestamo"]).ToString("yyyy-MM-dd") },
                { "hora", reader["horaPrestamo"].ToString() },
                { "alumno", reader["nombre"] == DBNull.Value ? "" : reader["nombre"].ToString() }
            });
                  }

                  reader.Close();

                  string query2 = @"
        SELECT no_equipo, id_tipo_actividad FROM (
            SELECT 
                e.no_equipo,
                ae.id_tipo_actividad,
                ae.fecha_Prestamo,
                ae.horaPrestamo,
                ROW_NUMBER() OVER(PARTITION BY e.no_equipo 
                    ORDER BY ae.fecha_Prestamo DESC, ae.horaPrestamo DESC) AS rn
            FROM actividadequipo ae
            JOIN equipos e ON ae.id_equipo = e.id_equipo
        ) x
        WHERE rn = 1";

                  SqlCommand cmd2 = new SqlCommand(query2, conn);
                  SqlDataReader r2 = cmd2.ExecuteReader();

                  while (r2.Read())
                  {
                      ultimoEventoReal[r2["no_equipo"].ToString()] =
                          Convert.ToInt32(r2["id_tipo_actividad"]);
                  }

                  r2.Close();
              }

              foreach (var grupo in actividadesPorEquipo)
              {
                  string noEquipo = grupo.Key;
                  List<Dictionary<string, string>> acts = grupo.Value;

                  double totalHoras = 0;
                  double totalSegundos = 0;

                  Dictionary<string, double> horasPorAlumno = new Dictionary<string, double>();
                  Dictionary<string, double> segundosPorAlumno = new Dictionary<string, double>();

                  for (int i = 0; i < acts.Count - 1; i++)
                  {
                      if (acts[i]["tipo"] == "4" && acts[i + 1]["tipo"] == "5")
                      {
                          DateTime prestamo, devolucion;

                          if (DateTime.TryParse(acts[i]["fecha"] + " " + acts[i]["hora"], out prestamo) &&
                              DateTime.TryParse(acts[i + 1]["fecha"] + " " + acts[i + 1]["hora"], out devolucion))
                          {
                              TimeSpan ts = devolucion - prestamo;

                              if (ts.TotalSeconds > 0)
                              {
                                  totalHoras += ts.TotalHours;
                                  totalSegundos += ts.TotalSeconds;

                                  string alumno = acts[i]["alumno"];

                                  if (!horasPorAlumno.ContainsKey(alumno))
                                  {
                                      horasPorAlumno[alumno] = 0;
                                      segundosPorAlumno[alumno] = 0;
                                  }

                                  horasPorAlumno[alumno] += ts.TotalHours;
                                  segundosPorAlumno[alumno] += ts.TotalSeconds;
                              }
                          }
                      }
                  }

                  if (totalSegundos <= 0)
                      continue;

                  int dias = (int)(totalSegundos / 86400);
                  int horasFmt = (int)((totalSegundos % 86400) / 3600);
                  int minutosFmt = (int)((totalSegundos % 3600) / 60);
                  int segundosFmt = (int)(totalSegundos % 60);

                  string tiempoEquipo =
                      dias.ToString("D2") + "/" +
                      horasFmt.ToString("D2") + "/" +
                      minutosFmt.ToString("D2") + "/" +
                      segundosFmt.ToString("D2");

                  List<Dictionary<string, object>> alumnosList = new List<Dictionary<string, object>>();

                  foreach (var h in horasPorAlumno)
                  {
                      double seg = segundosPorAlumno[h.Key];

                      int d2 = (int)(seg / 86400);
                      int h2 = (int)((seg % 86400) / 3600);
                      int m2 = (int)((seg % 3600) / 60);
                      int s2 = (int)(seg % 60);

                      string tiempoAlumno =
                          d2.ToString("D2") + "/" +
                          h2.ToString("D2") + "/" +
                          m2.ToString("D2") + "/" +
                          s2.ToString("D2");

                      alumnosList.Add(new Dictionary<string, object> {
                { "nombre", h.Key },
                { "horas", Math.Round(h.Value, 2).ToString() },
                { "segundos", (int)seg },
                { "tiempo_formateado", tiempoAlumno }
            });
                  }

                  int ultimoEvento =
                      ultimoEventoReal.ContainsKey(noEquipo)
                      ? ultimoEventoReal[noEquipo]
                      : -1;

                  Dictionary<string, object> reg = new Dictionary<string, object>();
                  reg["no_equipo"] = noEquipo;
                  reg["no_serie"] = seriePorEquipo[noEquipo];
                  reg["total_horas"] = Math.Round(totalHoras, 2);
                  reg["total_segundos"] = (int)totalSegundos;
                  reg["tiempo_formateado"] = tiempoEquipo;
                  reg["ultimo_evento"] = ultimoEvento;
                  reg["alumnos"] = alumnosList;

                  resultado.Add(reg);
              }

              resultado = resultado
                  .OrderByDescending(r => Convert.ToDouble(r["total_horas"]))
                  .Take(5)
                  .ToList();

              return new JavaScriptSerializer().Serialize(resultado);
          }










          [WebMethod]
          public string tiempoUsoEquiposFiltrado(string equipoFiltro, string fechaInicio, string fechaFin, string token)
          {
              List<Dictionary<string, object>> resultado = new List<Dictionary<string, object>>();

              string mensaje = equipoFiltro + fechaInicio + fechaFin;
              if (!ValidarToken(token, mensaje))
                  return "error = Token inválido o no autorizado.";

              DateTime inicio, fin;
              if (!DateTime.TryParse(fechaInicio, out inicio)) inicio = DateTime.MinValue;
              if (!DateTime.TryParse(fechaFin, out fin)) fin = DateTime.MaxValue;

              Dictionary<string, List<Dictionary<string, string>>> actividadesPorEquipo =
                  new Dictionary<string, List<Dictionary<string, string>>>();

              Dictionary<string, int> ultimoEventoReal = new Dictionary<string, int>();
              Dictionary<string, string> seriePorEquipo = new Dictionary<string, string>();

              using (SqlConnection conn = new SqlConnection(connectionString))
              {
                  conn.Open();

                  string query = @"
        SELECT 
            ae.id_equipo,
            ae.id_tipo_actividad,
            ae.fecha_Prestamo,
            ae.horaPrestamo,
            e.no_equipo,
            e.no_serie,
            a.nombre
        FROM actividadequipo ae
        JOIN equipos e ON ae.id_equipo = e.id_equipo
        LEFT JOIN alumnos a ON ae.id_alumno = a.id_alumno
        WHERE ae.fecha_Prestamo BETWEEN @inicio AND @fin
        ORDER BY ae.id_equipo, ae.fecha_Prestamo, ae.horaPrestamo";

                  SqlCommand cmd = new SqlCommand(query, conn);
                  cmd.Parameters.AddWithValue("@inicio", inicio);
                  cmd.Parameters.AddWithValue("@fin", fin);

                  SqlDataReader reader = cmd.ExecuteReader();

                  while (reader.Read())
                  {
                      string noEquipo = reader["no_equipo"].ToString();
                      string noSerie = reader["no_serie"].ToString();

                      if (!seriePorEquipo.ContainsKey(noEquipo))
                          seriePorEquipo[noEquipo] = noSerie;

                      if (!actividadesPorEquipo.ContainsKey(noEquipo))
                          actividadesPorEquipo[noEquipo] = new List<Dictionary<string, string>>();

                      actividadesPorEquipo[noEquipo].Add(new Dictionary<string, string> {
                { "tipo", reader["id_tipo_actividad"].ToString() },
                { "fecha", Convert.ToDateTime(reader["fecha_Prestamo"]).ToString("yyyy-MM-dd") },
                { "hora", reader["horaPrestamo"].ToString() },
                { "alumno", reader["nombre"] == DBNull.Value ? "" : reader["nombre"].ToString() }
            });
                  }

                  reader.Close();

                  string query2 = @"
        SELECT no_equipo, id_tipo_actividad FROM (
            SELECT 
                e.no_equipo,
                ae.id_tipo_actividad,
                ae.fecha_Prestamo,
                ae.horaPrestamo,
                ROW_NUMBER() OVER(PARTITION BY e.no_equipo 
                    ORDER BY ae.fecha_Prestamo DESC, ae.horaPrestamo DESC) AS rn
            FROM actividadequipo ae
            JOIN equipos e ON ae.id_equipo = e.id_equipo
        ) x
        WHERE rn = 1";

                  SqlCommand cmd2 = new SqlCommand(query2, conn);
                  SqlDataReader r2 = cmd2.ExecuteReader();

                  while (r2.Read())
                  {
                      ultimoEventoReal[r2["no_equipo"].ToString()] =
                          Convert.ToInt32(r2["id_tipo_actividad"]);
                  }

                  r2.Close();
              }

              foreach (var grupo in actividadesPorEquipo)
              {
                  string noEquipo = grupo.Key;
                  List<Dictionary<string, string>> acts = grupo.Value;

                  double totalHoras = 0;
                  double totalSegundos = 0;

                  Dictionary<string, double> horasPorAlumno = new Dictionary<string, double>();
                  Dictionary<string, double> segundosPorAlumno = new Dictionary<string, double>();

                  for (int i = 0; i < acts.Count - 1; i++)
                  {
                      if (acts[i]["tipo"] == "4" && acts[i + 1]["tipo"] == "5")
                      {
                          DateTime p, d;
                          if (DateTime.TryParse(acts[i]["fecha"] + " " + acts[i]["hora"], out p) &&
                              DateTime.TryParse(acts[i + 1]["fecha"] + " " + acts[i + 1]["hora"], out d))
                          {
                              TimeSpan ts = d - p;
                              if (ts.TotalSeconds > 0)
                              {
                                  totalHoras += ts.TotalHours;
                                  totalSegundos += ts.TotalSeconds;

                                  string alumno = acts[i]["alumno"];
                                  if (!horasPorAlumno.ContainsKey(alumno))
                                  {
                                      horasPorAlumno[alumno] = 0;
                                      segundosPorAlumno[alumno] = 0;
                                  }

                                  horasPorAlumno[alumno] += ts.TotalHours;
                                  segundosPorAlumno[alumno] += ts.TotalSeconds;
                              }
                          }
                      }
                  }

                  if (totalSegundos <= 0) continue;

                  int dias = (int)(totalSegundos / 86400);
                  int horasFmt = (int)((totalSegundos % 86400) / 3600);
                  int minutosFmt = (int)((totalSegundos % 3600) / 60);
                  int segundosFmt = (int)(totalSegundos % 60);

                  string tiempoEquipo =
                      dias.ToString("D2") + "/" +
                      horasFmt.ToString("D2") + "/" +
                      minutosFmt.ToString("D2") + "/" +
                      segundosFmt.ToString("D2");

                  List<Dictionary<string, object>> alumnosList = new List<Dictionary<string, object>>();

                  foreach (var h in horasPorAlumno)
                  {
                      double seg = segundosPorAlumno[h.Key];

                      alumnosList.Add(new Dictionary<string, object> {
                { "nombre", h.Key },
                { "horas", Math.Round(h.Value, 2).ToString() },
                { "segundos", (int)seg }
            });
                  }

                  Dictionary<string, object> reg = new Dictionary<string, object>();
                  reg["no_equipo"] = noEquipo;
                  reg["no_serie"] = seriePorEquipo[noEquipo];
                  reg["total_horas"] = Math.Round(totalHoras, 2);
                  reg["total_segundos"] = (int)totalSegundos;
                  reg["tiempo_formateado"] = tiempoEquipo;
                  reg["ultimo_evento"] = ultimoEventoReal.ContainsKey(noEquipo) ? ultimoEventoReal[noEquipo] : -1;
                  reg["alumnos"] = alumnosList;

                  resultado.Add(reg);
              }

              if (!string.IsNullOrEmpty(equipoFiltro))
                  resultado = resultado
                      .Where(r => r["no_serie"].ToString()
                      .IndexOf(equipoFiltro, StringComparison.OrdinalIgnoreCase) >= 0)
                      .ToList();

              return new JavaScriptSerializer().Serialize(resultado);
          }

          [WebMethod]
          public string alumnosConmasPrestamos(string token)
          {
              List<Dictionary<string, object>> resultado = new List<Dictionary<string, object>>();

              string mensaje = "";
              if (!ValidarToken(token, mensaje))
              {
                  return "error = Token inválido o no autorizado.";
              }

              using (SqlConnection conn = new SqlConnection(connectionString))
              {
                  conn.Open();

                  string query = @"
        SELECT TOP 7
            a.id_alumno,
            a.matricula,
            a.nombre,
            COUNT(*) AS total_prestamos
        FROM actividadequipo ae
        JOIN alumnos a ON ae.id_alumno = a.id_alumno
        WHERE ae.id_tipo_actividad = 4
        GROUP BY a.id_alumno, a.matricula, a.nombre
        ORDER BY total_prestamos DESC";

                  using (SqlCommand cmd = new SqlCommand(query, conn))
                  using (SqlDataReader reader = cmd.ExecuteReader())
                  {
                      while (reader.Read())
                      {
                          var alumno = new Dictionary<string, object>();
                          alumno["id_alumno"] = reader["id_alumno"].ToString();
                          alumno["matricula"] = reader["matricula"].ToString();
                          alumno["nombre"] = reader["nombre"].ToString();
                          alumno["total_prestamos"] = reader["total_prestamos"].ToString();
                          alumno["detalles"] = new List<Dictionary<string, object>>();

                          resultado.Add(alumno);
                      }
                  }

                  foreach (var alumno in resultado)
                  {
                      string detalleQuery = @"
            SELECT 
                e.no_serie,
                COUNT(*) AS cantidad
            FROM actividadequipo ae
            JOIN equipos e ON ae.id_equipo = e.id_equipo
            WHERE ae.id_tipo_actividad = 4 
              AND ae.id_alumno = @id_alumno
            GROUP BY e.no_serie
            ORDER BY cantidad DESC";

                      using (SqlCommand detalleCmd = new SqlCommand(detalleQuery, conn))
                      {
                          detalleCmd.Parameters.AddWithValue("@id_alumno", alumno["id_alumno"]);

                          using (SqlDataReader detalleReader = detalleCmd.ExecuteReader())
                          {
                              var detalles = (List<Dictionary<string, object>>)alumno["detalles"];

                              while (detalleReader.Read())
                              {
                                  var detalle = new Dictionary<string, object>();
                                  detalle["no_serie"] = detalleReader["no_serie"].ToString();
                                  detalle["cantidad"] = detalleReader["cantidad"].ToString();

                                  detalles.Add(detalle);
                              }
                          }
                      }
                  }
              }

              return new JavaScriptSerializer().Serialize(resultado);
          }



          [WebMethod]
          public string alumnosConmasPrestamosFiltro(string fechaInicio, string fechaFin, string token)
          {
              List<Dictionary<string, object>> resultado = new List<Dictionary<string, object>>();

              string mensaje = "" + fechaInicio + fechaFin;
              if (!ValidarToken(token, mensaje))
              {
                  return "error = Token inválido o no autorizado.";
              }

              using (SqlConnection conn = new SqlConnection(connectionString))
              {
                  conn.Open();

                  string query = @"
        SELECT TOP 7
            a.id_alumno,
            a.matricula,
            a.nombre,
            COUNT(*) AS total_prestamos
        FROM actividadequipo ae
        JOIN alumnos a ON ae.id_alumno = a.id_alumno
        WHERE ae.id_tipo_actividad = 4
          AND ae.fecha_Prestamo BETWEEN @inicio AND @fin
        GROUP BY a.id_alumno, a.matricula, a.nombre
        ORDER BY total_prestamos DESC";

                  using (SqlCommand cmd = new SqlCommand(query, conn))
                  {
                      cmd.Parameters.AddWithValue("@inicio", fechaInicio);
                      cmd.Parameters.AddWithValue("@fin", fechaFin);

                      using (SqlDataReader reader = cmd.ExecuteReader())
                      {
                          while (reader.Read())
                          {
                              var alumno = new Dictionary<string, object>();
                              alumno["id_alumno"] = reader["id_alumno"].ToString();
                              alumno["matricula"] = reader["matricula"].ToString();
                              alumno["nombre"] = reader["nombre"].ToString();
                              alumno["total_prestamos"] = reader["total_prestamos"].ToString();
                              alumno["detalles"] = new List<Dictionary<string, object>>();

                              resultado.Add(alumno);
                          }
                      }
                  }

                  foreach (var alumno in resultado)
                  {
                      string detalleQuery = @"
            SELECT 
                e.no_serie,
                COUNT(*) AS cantidad
            FROM actividadequipo ae
            JOIN equipos e ON ae.id_equipo = e.id_equipo
            WHERE ae.id_tipo_actividad = 4 
              AND ae.id_alumno = @id_alumno
              AND ae.fecha_Prestamo BETWEEN @inicio AND @fin
            GROUP BY e.no_serie
            ORDER BY cantidad DESC";

                      using (SqlCommand detalleCmd = new SqlCommand(detalleQuery, conn))
                      {
                          detalleCmd.Parameters.AddWithValue("@id_alumno", alumno["id_alumno"]);
                          detalleCmd.Parameters.AddWithValue("@inicio", fechaInicio);
                          detalleCmd.Parameters.AddWithValue("@fin", fechaFin);

                          using (SqlDataReader detalleReader = detalleCmd.ExecuteReader())
                          {
                              var detalles = (List<Dictionary<string, object>>)alumno["detalles"];

                              while (detalleReader.Read())
                              {
                                  var detalle = new Dictionary<string, object>();
                                  detalle["no_serie"] = detalleReader["no_serie"].ToString();
                                  detalle["cantidad"] = detalleReader["cantidad"].ToString();

                                  detalles.Add(detalle);
                              }
                          }
                      }
                  }
              }

              return new JavaScriptSerializer().Serialize(resultado);
          }


          [WebMethod]
          public string equiposMasPrestados(string token)
          {
              List<Dictionary<string, string>> resultado = new List<Dictionary<string, string>>();

              string mensaje = "";
              if (!ValidarToken(token, mensaje))
                  return "error = Token inválido o no autorizado.";

              using (SqlConnection conn = new SqlConnection(connectionString))
              {
                  conn.Open();

                  string query = @"
                SELECT TOP 5
                    e.no_serie AS no_serie,
                    COUNT(*) AS cantidad
                FROM actividadequipo ae
                JOIN equipos e ON ae.id_equipo = e.id_equipo
                WHERE ae.id_tipo_actividad = 4
                GROUP BY e.no_serie
                ORDER BY cantidad DESC";

                  using (SqlCommand cmd = new SqlCommand(query, conn))
                  using (SqlDataReader reader = cmd.ExecuteReader())
                  {
                      while (reader.Read())
                      {
                          var fila = new Dictionary<string, string>();
                          fila["no_serie"] = reader["no_serie"].ToString();
                          fila["cantidad"] = reader["cantidad"].ToString();
                          resultado.Add(fila);
                      }
                  }
              }

              return new JavaScriptSerializer().Serialize(resultado);
          }




          [WebMethod]
          public string equiposMasPrestadosFiltro(string fechaInicio, string fechaFin, string token)
          {
              List<Dictionary<string, string>> resultado = new List<Dictionary<string, string>>();

              string mensaje = fechaInicio + fechaFin;
              if (!ValidarToken(token, mensaje))
                  return "error = Token inválido o no autorizado.";

              using (SqlConnection conn = new SqlConnection(connectionString))
              {
                  conn.Open();

                  string query = @"
        SELECT TOP 10
            e.no_serie AS no_serie,
            COUNT(*) AS cantidad
        FROM actividadequipo ae
        JOIN equipos e ON ae.id_equipo = e.id_equipo
        WHERE ae.id_tipo_actividad = 4
          AND ae.fecha_Prestamo BETWEEN @inicio AND @fin
        GROUP BY e.no_serie
        ORDER BY cantidad DESC";

                  using (SqlCommand cmd = new SqlCommand(query, conn))
                  {
                      cmd.Parameters.AddWithValue("@inicio", fechaInicio);
                      cmd.Parameters.AddWithValue("@fin", fechaFin);

                      using (SqlDataReader reader = cmd.ExecuteReader())
                      {
                          while (reader.Read())
                          {
                              var fila = new Dictionary<string, string>();
                              fila["no_serie"] = reader["no_serie"].ToString();
                              fila["cantidad"] = reader["cantidad"].ToString();
                              resultado.Add(fila);
                          }
                      }
                  }
              }

              return new JavaScriptSerializer().Serialize(resultado);
          }




        //TERMINAN FUNCIONES PARA GRAFICAS


        // COMIENZAN CONTROLLERS PARA ADMINISTRACION DE EQUIPOS (ajustes editables)



        [WebMethod]
        public string obtenerEquiposConfiguracion(string token)
        {

            string mensaje = "";
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            try
            {
                List<Dictionary<string, string>> equipos = new List<Dictionary<string, string>>();

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    string query = "SELECT id_equipo, no_equipo, id_status, etq_equipo FROM equipos WHERE id_status IN (1, 5, 4)";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                var equipo = new Dictionary<string, string>();
                                equipo["id_equipo"] = reader["id_equipo"].ToString();
                                equipo["no_equipo"] = reader["no_equipo"].ToString();
                                equipo["id_status"] = reader["id_status"].ToString();
                                equipo["etq_equipo"] = reader["etq_equipo"].ToString(); 
                                equipos.Add(equipo);
                            }
                        }
                    }
                }

                return new JavaScriptSerializer().Serialize(equipos);
            }
            catch (Exception ex)
            {
                return "[]"; // Retorna array vacío en caso de error
            }
        }


        [WebMethod]
        public string obtenerDatosEquipoCompleto(int id_equipo, string nombreAdmin, string correo, string token)
        {
            string idAdmin = "NoIdAdmin";
            Dictionary<string, string> equipo = new Dictionary<string, string>();
            string mensaje = id_equipo + nombreAdmin + correo;

            if (!ValidarToken(token, mensaje))
                return "error = Token inválido o no autorizado.";

            try
            {
                if (!string.IsNullOrEmpty(correo))
                {
                    using (SqlConnection conn = new SqlConnection(connectionString))
                    {
                        conn.Open();
                        SqlCommand c = new SqlCommand("SELECT id_admin FROM administrador WHERE correo=@correo", conn);
                        c.Parameters.AddWithValue("@correo", correo);
                        object r = c.ExecuteScalar();
                        if (r != null) idAdmin = r.ToString();
                    }
                }

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    SqlCommand cmd = new SqlCommand(@"
                SELECT e.id_equipo,e.no_equipo,e.no_serie,e.modelo,e.etq_equipo,
                       e.id_status,es.name_status
                FROM equipos e
                LEFT JOIN estatusequipo es ON e.id_status=es.id_status
                WHERE e.id_equipo=@id_equipo", conn);
                    cmd.Parameters.AddWithValue("@id_equipo", id_equipo);

                    using (SqlDataReader rd = cmd.ExecuteReader())
                    {
                        if (rd.Read())
                        {
                            equipo["id_equipo"] = rd["id_equipo"].ToString();
                            equipo["no_equipo"] = rd["no_equipo"].ToString();
                            equipo["no_serie"] = rd["no_serie"].ToString();
                            equipo["modelo"] = rd["modelo"].ToString();
                            equipo["etq_equipo"] = rd["etq_equipo"].ToString();
                            equipo["id_status"] = rd["id_status"].ToString();
                            equipo["name_status"] = rd["name_status"].ToString();
                            equipo["id_admin"] = idAdmin;
                            equipo["nombre_admin"] = nombreAdmin;
                        }
                        else
                        {
                            equipo["error"] = "No se encontró equipo con id " + id_equipo;
                            equipo["id_admin"] = idAdmin;
                            equipo["nombre_admin"] = nombreAdmin;
                        }
                    }
                }
                return new JavaScriptSerializer().Serialize(equipo);
            }
            catch (Exception ex)
            {
                return new JavaScriptSerializer().Serialize(
                    new Dictionary<string, string> { { "error", ex.Message } });
            }
        }



        [WebMethod]
        public string CambiarStatusEquipo(int id_equipo, int id_status, string correo, string token)
        {
            string idAdmin = null;
            string mensaje = id_equipo + id_status + correo;

            if (!ValidarToken(token, mensaje))
                return "error = Token inválido o no autorizado.";

            try
            {
                if (!string.IsNullOrEmpty(correo))
                {
                    using (SqlConnection conn = new SqlConnection(connectionString))
                    {
                        conn.Open();
                        SqlCommand c = new SqlCommand("SELECT id_admin FROM administrador WHERE correo=@correo", conn);
                        c.Parameters.AddWithValue("@correo", correo);
                        object r = c.ExecuteScalar();
                        if (r != null) idAdmin = r.ToString();
                    }
                }

                if (string.IsNullOrEmpty(idAdmin))
                    return "error = No se pudo obtener el id_admin.";

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    SqlCommand up = new SqlCommand(
                        "UPDATE equipos SET id_status=@id_status WHERE id_equipo=@id_equipo", conn);
                    up.Parameters.AddWithValue("@id_equipo", id_equipo);
                    up.Parameters.AddWithValue("@id_status", id_status);
                    if (up.ExecuteNonQuery() == 0)
                        return "error = No se encontró el equipo.";

                    SqlCommand act = new SqlCommand(@"
                INSERT INTO actividadequipo
                (id_equipo,id_alumno,id_admin,id_tipo_actividad,fecha_Prestamo,horaPrestamo)
                VALUES
                (@id_equipo,NULL,@id_admin,@id_tipo,CAST(GETDATE() AS DATE),CAST(GETDATE() AS TIME))", conn);
                    act.Parameters.AddWithValue("@id_equipo", id_equipo);
                    act.Parameters.AddWithValue("@id_admin", idAdmin);
                    act.Parameters.AddWithValue("@id_tipo", id_status);
                    act.ExecuteNonQuery();
                }
                return "Cambio de status exitoso.";
            }
            catch (Exception ex)
            {
                return "error = " + ex.Message;
            }
        }







        [WebMethod]
        public string ActualizarInformaciondelEquipo(
            int id_equipo,
            string etq_equipo,
            string modelo,
            string no_serie,
            string correo,
            string token)
        {
            string idAdmin = null;

            // 🔐 Mensaje SIN id_status
            string mensaje = id_equipo + etq_equipo + modelo + no_serie + correo;

            if (!ValidarToken(token, mensaje))
                return "error = Token inválido o no autorizado.";

            if (!string.IsNullOrEmpty(correo))
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    SqlCommand c = new SqlCommand(
                        "SELECT id_admin FROM administrador WHERE correo=@correo", conn);
                    c.Parameters.AddWithValue("@correo", correo);
                    object r = c.ExecuteScalar();
                    if (r != null) idAdmin = r.ToString();
                }
            }

            if (string.IsNullOrEmpty(idAdmin))
                return "error = No se pudo obtener el id_admin.";

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    // 🔧 Actualizar SOLO información
                    SqlCommand up = new SqlCommand(@"
                UPDATE equipos
                SET etq_equipo = @etq_equipo,
                    modelo = @modelo,
                    no_serie = @no_serie
                WHERE id_equipo = @id_equipo", conn);

                    up.Parameters.AddWithValue("@id_equipo", id_equipo);
                    up.Parameters.AddWithValue("@etq_equipo", etq_equipo);
                    up.Parameters.AddWithValue("@modelo", modelo);
                    up.Parameters.AddWithValue("@no_serie", no_serie);

                    if (up.ExecuteNonQuery() == 0)
                        return "error = No se encontró el equipo.";

                    // 🧾 Registrar actividad: ACTUALIZADO
                    const int ID_ACTUALIZADO = 6; // ⬅️ AJUSTA SI TU ID ES OTRO

                    SqlCommand act = new SqlCommand(@"
                INSERT INTO actividadequipo
                (id_equipo,id_alumno,id_admin,id_tipo_actividad,fecha_Prestamo,horaPrestamo)
                VALUES
                (@id_equipo,NULL,@id_admin,@id_tipo,
                 CAST(GETDATE() AS DATE),CAST(GETDATE() AS TIME))", conn);

                    act.Parameters.AddWithValue("@id_equipo", id_equipo);
                    act.Parameters.AddWithValue("@id_admin", idAdmin);
                    act.Parameters.AddWithValue("@id_tipo", ID_ACTUALIZADO);
                    act.ExecuteNonQuery();
                }

                return "Actualización de información exitosa.";
            }
            catch (Exception ex)
            {
                return "error = " + ex.Message;
            }
        }







        [WebMethod]
        public string ObtenerHistorialEquipo(int id_equipo, string token)
        {        
            var historial = new List<Dictionary<string, string>>();

            string mensaje = id_equipo.ToString();

            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    string query = @"SELECT TOP 5
                            ae.id_alumno, 
                            ae.id_admin, 
                            ae.fecha_Prestamo AS fecha, 
                            ae.horaPrestamo AS hora, 
                            ta.descripcion AS tipo_actividad,
                            CASE 
                                WHEN ae.id_alumno IS NULL OR ae.id_alumno = 0 THEN 
                                    (SELECT nombre FROM administrador WHERE id_admin = ae.id_admin)
                                ELSE 
                                    (SELECT nombre FROM alumnos WHERE id_alumno = ae.id_alumno)
                            END AS responsable,
                            CASE
                                WHEN ae.id_alumno IS NULL OR ae.id_alumno = 0 THEN
                                    CAST(ae.id_admin AS VARCHAR)
                                ELSE
                                    (SELECT matricula FROM alumnos WHERE id_alumno = ae.id_alumno)
                            END AS matricula
                        FROM actividadequipo ae
                        LEFT JOIN tiposactividad ta ON ae.id_tipo_actividad = ta.id_tipo_actividad
                        WHERE ae.id_equipo = @id_equipo
                        ORDER BY ae.fecha_Prestamo DESC, ae.horaPrestamo DESC;";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@id_equipo", id_equipo);

                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                var registro = new Dictionary<string, string>();

                                registro["responsable"] = reader["responsable"] != DBNull.Value ? reader["responsable"].ToString() : "";
                                registro["matricula"] = reader["matricula"] != DBNull.Value ? reader["matricula"].ToString() : "";
                                registro["fecha"] = reader["fecha"] != DBNull.Value ? reader["fecha"].ToString() : "";
                                registro["hora"] = reader["hora"] != DBNull.Value ? reader["hora"].ToString() : "";
                                registro["tipo_actividad"] = reader["tipo_actividad"] != DBNull.Value ? reader["tipo_actividad"].ToString() : "";

                                historial.Add(registro);
                            }
                        }
                    }
                }

                return new JavaScriptSerializer().Serialize(historial);
            }
            catch (Exception ex)
            {
                return new JavaScriptSerializer().Serialize(new List<Dictionary<string, string>>
                {
                    new Dictionary<string, string> { { "error", ex.Message } }
                });
            }
        }


        [WebMethod]
        public string BuscarHistorialEquipoPorFechas(int id_equipo, string fechaInicio, string fechaFin, string token)
        {
            var historial = new List<Dictionary<string, string>>();

            string mensaje = "" + id_equipo + fechaInicio + fechaFin;

            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    string query = @"
                        SELECT 
                            ae.id_alumno, 
                            ae.id_admin, 
                            ae.fecha_Prestamo AS fecha, 
                            ae.horaPrestamo AS hora, 
                            ta.descripcion AS tipo_actividad,
                            CASE 
                                WHEN ae.id_alumno IS NULL OR ae.id_alumno = 0 THEN 
                                    (SELECT nombre FROM administrador WHERE id_admin = ae.id_admin)
                                ELSE 
                                    (SELECT nombre FROM alumnos WHERE id_alumno = ae.id_alumno)
                            END AS responsable,
                            CASE
                                WHEN ae.id_alumno IS NULL OR ae.id_alumno = 0 THEN
                                    CAST(ae.id_admin AS CHAR)
                                ELSE
                                    (SELECT matricula FROM alumnos WHERE id_alumno = ae.id_alumno)
                            END AS matricula
                        FROM actividadequipo ae
                        LEFT JOIN tiposactividad ta ON ae.id_tipo_actividad = ta.id_tipo_actividad
                        WHERE ae.id_equipo = @id_equipo
                            AND ae.fecha_Prestamo BETWEEN @fechaInicio AND @fechaFin
                        ORDER BY ae.fecha_Prestamo DESC, ae.horaPrestamo DESC";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@id_equipo", id_equipo);
                        cmd.Parameters.AddWithValue("@fechaInicio", fechaInicio);
                        cmd.Parameters.AddWithValue("@fechaFin", fechaFin);

                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                var registro = new Dictionary<string, string>();

                                registro["responsable"] = reader["responsable"] != DBNull.Value ? reader["responsable"].ToString() : "";
                                registro["matricula"] = reader["matricula"] != DBNull.Value ? reader["matricula"].ToString() : "";

                                registro["fecha"] = reader["fecha"] != DBNull.Value
                                    ? Convert.ToDateTime(reader["fecha"]).ToString("yyyy-MM-dd") : "";

                                registro["hora"] = reader["hora"] != DBNull.Value ? reader["hora"].ToString() : "";
                                registro["tipo_actividad"] = reader["tipo_actividad"] != DBNull.Value ? reader["tipo_actividad"].ToString() : "";

                                historial.Add(registro);
                            }
                        }
                    }
                }

                return new JavaScriptSerializer().Serialize(historial);
            }
            catch (Exception ex)
            {
                return new JavaScriptSerializer().Serialize(new List<Dictionary<string, string>>
                {
                    new Dictionary<string, string> { { "error", ex.Message } }
                });
            }
        }



        // TERMINAN CONTROLLERS PARA ADMINISTRACION DE EQUIPOS (ajustes editables)




        //FUNCIONES PARA DAR DE BAJA EQUIPOS


        [WebMethod]
        public string extraerEqParaEliminacion(string nom, string email, string token)
        {
            List<Dictionary<string, string>> listaEquipos = new List<Dictionary<string, string>>();

            string nombreAdmin = nom;
            string correo = email;
            string idAdmin = "";

            string mensaje = "" + nom + email;
            if (!ValidarToken(token, mensaje))
                return "error = Token inválido o no autorizado.";

            // Obtener id_admin
            if (!string.IsNullOrEmpty(correo))
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    string query = "SELECT id_admin FROM administrador WHERE correo = @correo";
                    SqlCommand cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@correo", correo);
                    object result = cmd.ExecuteScalar();
                    idAdmin = result != null ? result.ToString() : "";
                }
            }

            // 🔥 AHORA TAMBIÉN TRAEMOS etq_equipo
            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();
                string query = @"
            SELECT id_equipo, no_equipo, etq_equipo, id_status
            FROM equipos
            WHERE id_status IN (5, 1)";

                SqlCommand cmd = new SqlCommand(query, conn);

                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var equipo = new Dictionary<string, string>
                {
                    { "id_equipo", reader["id_equipo"].ToString() },
                    { "no_equipo", reader["no_equipo"].ToString() },
                    { "etq_equipo", reader["etq_equipo"].ToString() }, // ✅ NUEVO
                    { "id_status", reader["id_status"].ToString() },
                    { "id_admin", idAdmin },
                    { "nombre_admin", nombreAdmin }
                };

                        listaEquipos.Add(equipo);
                    }
                }
            }

            return new JavaScriptSerializer().Serialize(listaEquipos);
        }





        [WebMethod]
        public string ElimincaciondeEquipo(int id_equipo, string email, string token)
        {
            string id_admin = "";
            string mensaje = "" + id_equipo + email;

            if (!ValidarToken(token, mensaje))
                return "error = Token inválido o no autorizado.";

            if (email != "")
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    string query = "SELECT id_admin FROM administrador WHERE correo = @correo";
                    SqlCommand cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@correo", email);
                    object result = cmd.ExecuteScalar();
                    id_admin = result != null ? result.ToString() : "";
                }
            }
            else
                return "No hay sesión iniciada.";

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();

                // 🔥 1. BAJA + LIMPIAR ETIQUETA
                string updateQuery = @"
            UPDATE equipos 
            SET id_status = 2,
                etq_equipo = NULL
            WHERE id_equipo = @id_equipo";

                SqlCommand updateCmd = new SqlCommand(updateQuery, conn);
                updateCmd.Parameters.AddWithValue("@id_equipo", id_equipo);
                int filasAfectadas = updateCmd.ExecuteNonQuery();

                if (filasAfectadas > 0)
                {
                    // 🔥 2. REGISTRAR ACTIVIDAD (BAJA)
                    string insertQuery = @"
                INSERT INTO actividadequipo
                (id_equipo, id_alumno, id_admin, id_tipo_actividad, fecha_Prestamo, horaPrestamo)
                VALUES
                (@id_equipo, NULL, @id_admin, 2,
                 CAST(GETDATE() AS DATE), CAST(GETDATE() AS TIME))";

                    SqlCommand insertCmd = new SqlCommand(insertQuery, conn);
                    insertCmd.Parameters.AddWithValue("@id_equipo", id_equipo);
                    insertCmd.Parameters.AddWithValue("@id_admin", id_admin);
                    insertCmd.ExecuteNonQuery();

                    return "Equipo dado de baja, etiqueta liberada y actividad registrada.";
                }
                else
                {
                    return "No se encontró el equipo para actualizar.";
                }
            }
        }



        //TERMINAN FUNCIONES PARA DAR DE BAJA EQUIPOS

        //Funcion para abrir con tabs

        [WebMethod]
        public string devolucionPorTabsMuestraModal(string matricula, string correo, string token)
        {
            var resultado = new Dictionary<string, string>();

            if (string.IsNullOrWhiteSpace(matricula) ||
                !System.Text.RegularExpressions.Regex.IsMatch(matricula, @"^[0-9]{6}$"))
            {
                return new JavaScriptSerializer().Serialize(
                    new { error = "Formato de matrícula inválido. Debe tener 6 dígitos." }
                );
            }

            string mensaje = "" + matricula + correo;

            if (!ValidarToken(token, mensaje))
            {
                return new JavaScriptSerializer().Serialize(
                    new { error = "Token inválido o no autorizado" }
                );
            }

            try
            {
                string idAdmin = "";

                if (correo != null)
                {
                    using (SqlConnection conn = new SqlConnection(connectionString))
                    {
                        conn.Open();
                        string queryAdmin = "SELECT id_admin FROM administrador WHERE correo = @correo";

                        SqlCommand cmdAdmin = new SqlCommand(queryAdmin, conn);
                        cmdAdmin.Parameters.AddWithValue("@correo", correo);

                        object idAdminObj = cmdAdmin.ExecuteScalar();
                        idAdmin = idAdminObj != null ? idAdminObj.ToString() : "";
                    }
                }

                if (string.IsNullOrEmpty(idAdmin))
                {
                    resultado.Add("error", "No se encontró el id_admin en la sesión.");
                    return new JavaScriptSerializer().Serialize(resultado);
                }

                string idAlumno = "";
                string nombre = "", grupo = "", imagen = "";

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    string queryAlumno = @"
                SELECT TOP 1 id_alumno, nombre, grupo, imagen
                FROM alumnos
                WHERE matricula = @matricula";

                    SqlCommand cmdAlumno = new SqlCommand(queryAlumno, conn);
                    cmdAlumno.Parameters.AddWithValue("@matricula", matricula);

                    using (var reader = cmdAlumno.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            idAlumno = reader["id_alumno"].ToString();
                            nombre = reader["nombre"].ToString();
                            grupo = reader["grupo"].ToString();
                            imagen = reader["imagen"].ToString();
                        }
                        else
                        {
                            resultado.Add("error", "No se encontró el alumno con la matrícula proporcionada.");
                            return new JavaScriptSerializer().Serialize(resultado);
                        }
                    }
                }

                string idEquipo = "", noEquipo = "", etqEquipo = "";

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    string queryEquipo = @"
                SELECT TOP 1 
                    ae.id_equipo,
                    ae.id_tipo_actividad,
                    e.no_equipo,
                    e.etq_equipo
                FROM actividadequipo ae
                JOIN equipos e ON ae.id_equipo = e.id_equipo
                WHERE ae.id_alumno = @idAlumno
                  AND ae.id_tipo_actividad = 4
                  AND e.id_status = 4
                ORDER BY 
                    ae.fecha_Prestamo DESC,
                    ae.horaPrestamo DESC,
                    ae.id_actEquipo DESC";

                    SqlCommand cmdEq = new SqlCommand(queryEquipo, conn);
                    cmdEq.Parameters.AddWithValue("@idAlumno", idAlumno);

                    using (var reader = cmdEq.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            idEquipo = reader["id_equipo"].ToString();
                            noEquipo = reader["no_equipo"].ToString();
                            etqEquipo = reader["etq_equipo"].ToString();
                        }
                        else
                        {
                            resultado.Add("error", "El alumno no tiene equipo activo.");
                            return new JavaScriptSerializer().Serialize(resultado);
                        }
                    }
                }

                resultado.Add("id_admin", idAdmin);
                resultado.Add("id_alumno", idAlumno);
                resultado.Add("nombre", nombre);
                resultado.Add("matricula", matricula);
                resultado.Add("grupo", grupo);
                resultado.Add("imagen", imagen);
                resultado.Add("id_equipo", idEquipo);
                resultado.Add("no_equipo", noEquipo);
                resultado.Add("etq_equipo", etqEquipo);
            }
            catch (Exception ex)
            {
                resultado.Add("error", "❌ Error inesperado: " + ex.Message);
            }

            return new JavaScriptSerializer().Serialize(resultado);
        }


// TERMINA FUNCION PARA BOTON CON TAB


        //FUNCIONES PARA ELIMINAR EQUIPOS

        [WebMethod]
        public string ObtenerEquiposEliminados(string token)
        {
            string mensaje = ""; // token simple como lo usas en ObtenerEquipos
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            var lista = new List<Dictionary<string, string>>();

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    string query = "SELECT id_equipo, no_equipo, modelo, no_serie, id_status FROM equipos WHERE id_status = 2";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var eq = new Dictionary<string, string>();
                            eq["id_equipo"] = reader["id_equipo"].ToString();
                            eq["no_equipo"] = reader["no_equipo"].ToString();
                            eq["modelo"] = reader["modelo"].ToString();
                            eq["no_serie"] = reader["no_serie"].ToString();
                            eq["id_status"] = reader["id_status"].ToString();

                            lista.Add(eq);
                        }
                    }
                }

                return new JavaScriptSerializer().Serialize(lista);
            }
            catch (Exception ex)
            {
                return "{\"error\":\"" + ex.Message.Replace("\"", "'") + "\"}";
            }
        }



        [WebMethod]
        public string ObtenerDatosEquipoEliminado(int id_equipo, string token)
        {
            string mensaje = id_equipo.ToString();

            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            var equipo = new Dictionary<string, string>();

            try
            {
                // ===============================
                //   PRIMERA CONSULTA: INFO BASE
                // ===============================
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    string query = @"
                SELECT e.id_equipo, e.no_equipo, e.no_serie, e.modelo, e.id_status, es.name_status
                FROM equipos e
                LEFT JOIN estatusequipo es ON e.id_status = es.id_status
                WHERE e.id_equipo = @id_equipo AND e.id_status = 2";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@id_equipo", id_equipo);

                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                equipo["id_equipo"] = reader["id_equipo"].ToString();
                                equipo["no_equipo"] = reader["no_equipo"].ToString();
                                equipo["no_serie"] = reader["no_serie"].ToString();
                                equipo["modelo"] = reader["modelo"].ToString();
                                equipo["id_status"] = reader["id_status"].ToString();
                                equipo["name_status"] = reader["name_status"].ToString();
                            }
                            else
                            {
                                equipo["error"] = "No se encontró equipo eliminado con ese ID.";
                                return new JavaScriptSerializer().Serialize(equipo);
                            }
                        }
                    }
                }

                // ==========================================
                //   SEGUNDA CONSULTA: FECHA Y HORA DE BAJA
                // ==========================================
                using (SqlConnection conn2 = new SqlConnection(connectionString))
                {
                    conn2.Open();

                    string queryBaja = @"
                SELECT TOP 1 fecha_Prestamo, horaPrestamo
                FROM actividadequipo
                WHERE id_equipo = @id_equipo AND id_tipo_actividad = 2
                ORDER BY fecha_Prestamo DESC, horaPrestamo DESC";

                    using (SqlCommand cmdBaja = new SqlCommand(queryBaja, conn2))
                    {
                        cmdBaja.Parameters.AddWithValue("@id_equipo", id_equipo);

                        using (SqlDataReader reader2 = cmdBaja.ExecuteReader())
                        {
                            if (reader2.Read())
                            {
                                // FECHA — formato YYYY-MM-DD
                                equipo["fecha_baja"] = Convert
                                    .ToDateTime(reader2["fecha_Prestamo"])
                                    .ToString("yyyy-MM-dd");

                                // HORA — solo HH:mm
                                string hora = reader2["horaPrestamo"].ToString();
                                equipo["hora_baja"] = hora.Substring(0, 5);
                            }
                        }
                    }
                }

                return new JavaScriptSerializer().Serialize(equipo);
            }
            catch (Exception ex)
            {
                return "{\"error\":\"" + ex.Message.Replace("\"", "'") + "\"}";
            }
        }

       //Terminan funciones para eliminar



        //Funcion para las cards de los alumnos

        [WebMethod]
        public string ObtenerAlumnosActivos(string token)
        {
            var serializer = new JavaScriptSerializer();
            var alumnos = new List<Dictionary<string, object>>();

            string mensaje = "";

            // 🔐 Validación de token (NO TOCAR, ya existe en tu sistema)
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                try
                {
                    conn.Open();

                    string query = @"
                SELECT 
                    id_alumno,
                    nombre,
                    matricula,
                    grupo,
                    block_Al,
                    asig_eq
                FROM alumnos
                WHERE status_alumno = 1";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var alumno = new Dictionary<string, object>();

                            alumno["id_alumno"] = reader["id_alumno"];
                            alumno["nombre"] = reader["nombre"].ToString();
                            alumno["matricula"] = reader["matricula"].ToString();
                            alumno["grupo"] = reader["grupo"].ToString();
                            alumno["block_Al"] = Convert.ToInt32(reader["block_Al"]);
                            alumno["asig_eq"] = (reader["asig_eq"] == DBNull.Value)
                                ? (object)null
                                : Convert.ToInt32(reader["asig_eq"]);

                            alumnos.Add(alumno);
                        }
                    }
                }
                catch (Exception ex)
                {
                    return serializer.Serialize(new
                    {
                        error = ex.Message
                    });
                }
            }

            // ✅ ARRAY JSON
            return serializer.Serialize(alumnos);
        }

        //Funciones para Bloqueo y Desbloqueo de alumnos
        // ===============================
        // BLOQUEO ALUMNO
        // ===============================
        [WebMethod]
        public string RegistrarBloqueoAlumno(
            string id_alumno,
            string id_user,
            string fe_bloq,
            string fe_desbloc,
            string day_block,
            string descrip_block,
            string token
        )
        {
            var serializer = new JavaScriptSerializer();

            string mensaje = "" + id_alumno + id_user + fe_bloq + fe_desbloc + day_block + descrip_block;
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            try
            {
                if (string.IsNullOrWhiteSpace(id_alumno))
                    return serializer.Serialize(new { error = "Falta id_alumno." });

                if (string.IsNullOrWhiteSpace(id_user))
                    return serializer.Serialize(new { error = "Falta id_user." });

                if (string.IsNullOrWhiteSpace(fe_bloq))
                    return serializer.Serialize(new { error = "Falta fe_bloq." });

                if (string.IsNullOrWhiteSpace(fe_desbloc))
                    return serializer.Serialize(new { error = "Falta fe_desbloc." });

                if (string.IsNullOrWhiteSpace(day_block))
                    return serializer.Serialize(new { error = "Falta day_block." });

                if (string.IsNullOrWhiteSpace(descrip_block))
                    return serializer.Serialize(new { error = "Falta descrip_block." });

                int dias = 0;
                if (!int.TryParse(day_block, out dias) || dias <= 0)
                    return serializer.Serialize(new { error = "day_block inválido." });

                // ==========================
                // 🔥 HORA CDMX DESDE BACKEND
                // ==========================
                DateTime utcNow = DateTime.UtcNow;
                TimeZoneInfo zonaMX = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time (Mexico)");
                DateTime horaMX = TimeZoneInfo.ConvertTimeFromUtc(utcNow, zonaMX);
                string horaActual = horaMX.ToString("HH:mm:ss");

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    // validar alumno activo
                    string qExiste = @"SELECT COUNT(1) 
                       FROM alumnos 
                       WHERE id_alumno = @id_alumno AND status_alumno = 1";
                    SqlCommand cmdExiste = new SqlCommand(qExiste, conn);
                    cmdExiste.Parameters.AddWithValue("@id_alumno", id_alumno);

                    int existe = Convert.ToInt32(cmdExiste.ExecuteScalar());
                    if (existe == 0)
                        return serializer.Serialize(new { error = "Alumno no encontrado o inactivo." });

                    // ==========================
                    // INSERT BlockAlumnos
                    // ==========================
                    string qInsert = @"
                INSERT INTO BlockAlumnos
                (
                    id_alumno,
                    id_user,
                    fe_bloq,
                    day_block,
                    fe_desbloc,
                    descrip_block,
                    ho_block
                )
                VALUES
                (
                    @id_alumno,
                    @id_user,
                    @fe_bloq,
                    @day_block,
                    @fe_desbloc,
                    @descrip_block,
                    @ho_block
                )";

                    SqlCommand cmdInsert = new SqlCommand(qInsert, conn);
                    cmdInsert.Parameters.AddWithValue("@id_alumno", id_alumno);
                    cmdInsert.Parameters.AddWithValue("@id_user", id_user);
                    
                    cmdInsert.Parameters.AddWithValue("@day_block", dias);

                    DateTime fechaBloq;
                    DateTime fechaDesbloq;

                    string[] formatos = {
                            "dd/MM/yyyy",
                            "yyyy-MM-dd",
                            "dd-MM-yyyy",
                            "yyyy/MM/dd"
                        };

                    if (!DateTime.TryParseExact(fe_bloq, formatos,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out fechaBloq))
                    {
                        return serializer.Serialize(new { error = "Formato inválido en fe_bloq: " + fe_bloq });
                    }

                    if (!DateTime.TryParseExact(fe_desbloc, formatos,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out fechaDesbloq))
                    {
                        return serializer.Serialize(new { error = "Formato inválido en fe_desbloc: " + fe_desbloc });
                    }

                    cmdInsert.Parameters.Add("@fe_bloq", SqlDbType.Date).Value = fechaBloq;
                    cmdInsert.Parameters.Add("@fe_desbloc", SqlDbType.Date).Value = fechaDesbloq;


                    cmdInsert.Parameters.AddWithValue("@descrip_block", descrip_block);
                    cmdInsert.Parameters.AddWithValue("@ho_block", horaActual);

                    int filasInsert = cmdInsert.ExecuteNonQuery();

                    // UPDATE alumnos.block_Al = 1
                    string qUpd = @"UPDATE alumnos SET block_Al = 1 WHERE id_alumno = @id_alumno";
                    SqlCommand cmdUpd = new SqlCommand(qUpd, conn);
                    cmdUpd.Parameters.AddWithValue("@id_alumno", id_alumno);

                    int filasUpd = cmdUpd.ExecuteNonQuery();

                    return serializer.Serialize(new { success = true, insert = filasInsert, update = filasUpd });
                }
            }
            catch (Exception ex)
            {
                return serializer.Serialize(new { error = ex.Message });
            }
        }



        [WebMethod]
        public string ObtenerUltimoBloqueoAlumno(
            string id_alumno,
            string token
        )
        {
            var serializer = new JavaScriptSerializer();

            string mensaje = "" + id_alumno;
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            try
            {
                if (string.IsNullOrWhiteSpace(id_alumno))
                    return serializer.Serialize(new { error = "Falta id_alumno." });

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    // ==========================
                    // VALIDAR ALUMNO Y QUE ESTÉ BLOQUEADO
                    // ==========================
                    string qAlumno = @"
                SELECT block_Al
                FROM alumnos
                WHERE id_alumno = @id_alumno
            ";

                    SqlCommand cmdAlumno = new SqlCommand(qAlumno, conn);
                    cmdAlumno.Parameters.AddWithValue("@id_alumno", id_alumno);

                    object resAlumno = cmdAlumno.ExecuteScalar();

                    if (resAlumno == null)
                        return serializer.Serialize(new { error = "Alumno no encontrado." });

                    int blockAl = Convert.ToInt32(resAlumno);

                    if (blockAl != 1)
                        return serializer.Serialize(new { error = "El alumno no está bloqueado." });

                    // ==========================
                    // OBTENER BLOQUEO ACTIVO (op_aceptada = 0)
                    // ==========================
                    string qBlock = @"
                SELECT TOP 1
                    id_block,
                    id_alumno,
                    id_user,
                    fe_bloq,
                    day_block,
                    fe_desbloc,
                    descrip_block
                FROM BlockAlumnos
                WHERE id_alumno = @id_alumno
                  AND op_aceptada = 0
            ";

                    SqlCommand cmdBlock = new SqlCommand(qBlock, conn);
                    cmdBlock.Parameters.AddWithValue("@id_alumno", id_alumno);

                    SqlDataReader dr = cmdBlock.ExecuteReader();

                    if (!dr.Read())
                        return serializer.Serialize(new { error = "No existe un bloqueo activo para este alumno." });

                    var data = new
                    {
                        id_block = dr["id_block"],
                        id_alumno = dr["id_alumno"],
                        id_user = dr["id_user"],
                        fe_bloq = dr["fe_bloq"],
                        day_block = dr["day_block"],
                        fe_desbloc = dr["fe_desbloc"],
                        descrip_block = dr["descrip_block"]
                    };

                    dr.Close();

                    return serializer.Serialize(data);
                }
            }
            catch (Exception ex)
            {
                return serializer.Serialize(new { error = ex.Message });
            }
        }




        [WebMethod]
        public string DesbloquearAlumnoAntesDeTiempo(
            string id_alumno,
            string id_user,
            string fec_problock,
            string fec_prodesblock,
            string fe_desbloqueado,
            string descripcion_desblock,
            string token
        )
        {
            var serializer = new JavaScriptSerializer();

            string mensaje = "" + id_alumno + id_user + fec_problock + fec_prodesblock + fe_desbloqueado + descripcion_desblock;
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            try
            {
                if (string.IsNullOrWhiteSpace(id_alumno))
                    return serializer.Serialize(new { error = "Falta id_alumno." });

                if (string.IsNullOrWhiteSpace(id_user))
                    return serializer.Serialize(new { error = "Falta id_user." });

                if (string.IsNullOrWhiteSpace(fec_problock))
                    return serializer.Serialize(new { error = "Falta fec_problock." });

                if (string.IsNullOrWhiteSpace(fec_prodesblock))
                    return serializer.Serialize(new { error = "Falta fec_prodesblock." });

                if (string.IsNullOrWhiteSpace(fe_desbloqueado))
                    return serializer.Serialize(new { error = "Falta fe_desbloqueado." });

                if (string.IsNullOrWhiteSpace(descripcion_desblock))
                    descripcion_desblock = "el administrador nos justifico el desbloqueo";

                // ==========================
                // 🔥 HORA CDMX DESDE BACKEND
                // ==========================
                DateTime utcNow = DateTime.UtcNow;
                TimeZoneInfo zonaMX = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time (Mexico)");
                DateTime horaMX = TimeZoneInfo.ConvertTimeFromUtc(utcNow, zonaMX);
                string horaActual = horaMX.ToString("HH:mm:ss");

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    using (SqlTransaction tx = conn.BeginTransaction())
                    {
                        try
                        {
                            // ==========================
                            // VALIDAR ALUMNO BLOQUEADO
                            // ==========================
                            string qAlumno = @"
                        SELECT block_Al
                        FROM alumnos
                        WHERE id_alumno = @id_alumno
                    ";

                            SqlCommand cmdAlumno = new SqlCommand(qAlumno, conn, tx);
                            cmdAlumno.Parameters.AddWithValue("@id_alumno", id_alumno);

                            object resAlumno = cmdAlumno.ExecuteScalar();

                            if (resAlumno == null)
                                return serializer.Serialize(new { error = "Alumno no encontrado." });

                            int blockAl = Convert.ToInt32(resAlumno);

                            if (blockAl != 1)
                                return serializer.Serialize(new { error = "El alumno no está bloqueado." });

                            // ==========================
                            // INSERT DESBLOQUEO
                            // ==========================
                            string qInsert = @"
                        INSERT INTO desbloqueo_al
                        (
                            id_alumno,
                            id_user,
                            fec_problock,
                            fec_prodesblock,
                            fe_desbloqueado,
                            descripcion_desblock,
                            ho_desbloqueado
                        )
                        VALUES
                        (
                            @id_alumno,
                            @id_user,
                            @fec_problock,
                            @fec_prodesblock,
                            @fe_desbloqueado,
                            @descripcion_desblock,
                            @ho_desbloqueado
                        )
                    ";
                            DateTime proBlockDT, proDesblockDT, desbloqueadoDT;

                            // 🔥 Agregamos yyyy-dd-MM porque eso es lo que te está llegando
                            string[] formatos = {
                                "dd/MM/yyyy",
                                "yyyy-MM-dd",
                                "dd-MM-yyyy",
                                "yyyy/MM/dd",
                                "yyyy-dd-MM"
                            };

                            if (!DateTime.TryParseExact(fec_problock, formatos,
                                CultureInfo.InvariantCulture,
                                DateTimeStyles.None,
                                out proBlockDT))
                            {
                                return serializer.Serialize(new { error = "Formato inválido en fec_problock: " + fec_problock });
                            }

                            if (!DateTime.TryParseExact(fec_prodesblock, formatos,
                                CultureInfo.InvariantCulture,
                                DateTimeStyles.None,
                                out proDesblockDT))
                            {
                                return serializer.Serialize(new { error = "Formato inválido en fec_prodesblock: " + fec_prodesblock });
                            }

                            if (!DateTime.TryParseExact(fe_desbloqueado, formatos,
                                CultureInfo.InvariantCulture,
                                DateTimeStyles.None,
                                out desbloqueadoDT))
                            {
                                return serializer.Serialize(new { error = "Formato inválido en fe_desbloqueado: " + fe_desbloqueado });
                            }


                            SqlCommand cmdInsert = new SqlCommand(qInsert, conn, tx);
                            cmdInsert.Parameters.AddWithValue("@id_alumno", id_alumno);
                            cmdInsert.Parameters.AddWithValue("@id_user", id_user);
                            cmdInsert.Parameters.Add("@fec_problock", SqlDbType.Date).Value = proBlockDT;
                            cmdInsert.Parameters.Add("@fec_prodesblock", SqlDbType.Date).Value = proDesblockDT;
                            cmdInsert.Parameters.Add("@fe_desbloqueado", SqlDbType.Date).Value = desbloqueadoDT;
                            cmdInsert.Parameters.AddWithValue("@descripcion_desblock", descripcion_desblock);
                            cmdInsert.Parameters.AddWithValue("@ho_desbloqueado", horaActual);

                            int filasInsert = cmdInsert.ExecuteNonQuery();

                            // ==========================
                            // CERRAR BLOQUEO ACTIVO
                            // ==========================
                            string qUpdateBlock = @"
                        UPDATE BlockAlumnos
                        SET op_aceptada = 1
                        WHERE id_alumno = @id_alumno
                          AND op_aceptada = 0
                    ";

                            SqlCommand cmdUpdateBlock = new SqlCommand(qUpdateBlock, conn, tx);
                            cmdUpdateBlock.Parameters.AddWithValue("@id_alumno", id_alumno);

                            int filasBlock = cmdUpdateBlock.ExecuteNonQuery();

                            // ==========================
                            // UPDATE ALUMNOS
                            // ==========================
                            string qUpdateAlumno = @"
                        UPDATE alumnos
                        SET block_Al = 0
                        WHERE id_alumno = @id_alumno
                    ";

                            SqlCommand cmdUpdateAlumno = new SqlCommand(qUpdateAlumno, conn, tx);
                            cmdUpdateAlumno.Parameters.AddWithValue("@id_alumno", id_alumno);

                            int filasUpdate = cmdUpdateAlumno.ExecuteNonQuery();

                            tx.Commit();

                            return serializer.Serialize(new
                            {
                                success = true,
                                desbloqueo_insert = filasInsert,
                                bloqueos_cerrados = filasBlock,
                                alumno_update = filasUpdate
                            });
                        }
                        catch (Exception exTx)
                        {
                            tx.Rollback();
                            return serializer.Serialize(new { error = exTx.Message });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                return serializer.Serialize(new { error = ex.Message });
            }
        }

        // ===============================
        // ACTUALIZAR DÍAS BLOQUEADOS
        // ===============================
        [WebMethod]
        public string ActualizarDiasBloqueado(string token)
        {
            var serializer = new JavaScriptSerializer();

            string mensaje = "";
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    // ==========================
                    // OBTENER BLOQUEOS ACTIVOS
                    // ==========================
                    string qSelect = @"
                SELECT
                    id_block,
                    fe_bloq,
                    fe_desbloc
                FROM BlockAlumnos
                WHERE op_aceptada = 0
            ";

                    SqlCommand cmdSelect = new SqlCommand(qSelect, conn);
                    SqlDataReader dr = cmdSelect.ExecuteReader();

                    List<Dictionary<string, object>> lista = new List<Dictionary<string, object>>();

                    while (dr.Read())
                    {
                        int id_block = Convert.ToInt32(dr["id_block"]);

                        // fe_bloq viene "YYYY-DD-MM" (hay que normalizarlo)
                        DateTime fe_bloq_raw = Convert.ToDateTime(dr["fe_bloq"]).Date;
                        DateTime fe_bloq;

                        try
                        {
                            // swap DD <-> MM
                            fe_bloq = new DateTime(fe_bloq_raw.Year, fe_bloq_raw.Day, fe_bloq_raw.Month);
                        }
                        catch
                        {
                            fe_bloq = fe_bloq_raw; // fallback
                        }

                        // fe_desbloc viene "YYYY-MM-DD" (se deja tal cual)
                        DateTime fe_desbloc = Convert.ToDateTime(dr["fe_desbloc"]).Date;

                        int day_block = (int)(fe_desbloc - fe_bloq).TotalDays;
                        if (day_block < 0) day_block = 0;

                        Dictionary<string, object> item = new Dictionary<string, object>();
                        item["id_block"] = id_block;
                        item["day_block"] = day_block;

                        lista.Add(item);
                    }

                    dr.Close();

                    // ==========================
                    // ACTUALIZAR DAY_BLOCK
                    // ==========================
                    foreach (Dictionary<string, object> item in lista)
                    {
                        string qUpdate = @"
                    UPDATE BlockAlumnos
                    SET day_block = @day_block
                    WHERE id_block = @id_block
                ";

                        SqlCommand cmdUpdate = new SqlCommand(qUpdate, conn);
                        cmdUpdate.Parameters.AddWithValue("@day_block", item["day_block"]);
                        cmdUpdate.Parameters.AddWithValue("@id_block", item["id_block"]);
                        cmdUpdate.ExecuteNonQuery();
                    }

                    return serializer.Serialize(new
                    {
                        success = true,
                        registros_actualizados = lista.Count
                    });
                }
            }
            catch (Exception ex)
            {
                return serializer.Serialize(new { error = ex.Message });
            }
        }



        [WebMethod]
        public string DesbloquearAlumnosAutomaticamente(string token)
        {
            var serializer = new JavaScriptSerializer();
            string mensaje = "";

            // ==========================
            // VALIDAR TOKEN
            // ==========================
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            int desbloqueados = 0;

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    using (SqlTransaction tx = conn.BeginTransaction())
                    {
                        try
                        {
                            // ==========================
                            // 🔥 HORA CDMX DESDE BACKEND
                            // ==========================
                            DateTime utcNow = DateTime.UtcNow;
                            TimeZoneInfo zonaMX = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time (Mexico)");
                            DateTime horaMX = TimeZoneInfo.ConvertTimeFromUtc(utcNow, zonaMX);
                            string horaActual = horaMX.ToString("HH:mm:ss");
                            DateTime fechaActualMX = horaMX.Date;

                            // ======================================
                            // 1️⃣ OBTENER BLOQUEOS ACTIVOS VENCIDOS
                            // ======================================
                            string queryBloqueos = @"
                        SELECT id_block, id_alumno, fe_bloq, fe_desbloc
                        FROM BlockAlumnos
                        WHERE op_aceptada = 0
                          AND fe_desbloc <= @fechaActual
                    ";

                            SqlCommand cmdBloqueos = new SqlCommand(queryBloqueos, conn, tx);
                            cmdBloqueos.Parameters.AddWithValue("@fechaActual", fechaActualMX);

                            SqlDataReader reader = cmdBloqueos.ExecuteReader();

                            var listaBloqueos = new List<Dictionary<string, object>>();

                            while (reader.Read())
                            {
                                listaBloqueos.Add(new Dictionary<string, object>
                        {
                            { "id_block", Convert.ToInt32(reader["id_block"]) },
                            { "id_alumno", Convert.ToInt32(reader["id_alumno"]) },
                            { "fe_bloq", Convert.ToDateTime(reader["fe_bloq"]) },
                            { "fe_desbloc", Convert.ToDateTime(reader["fe_desbloc"]) }
                        });
                            }

                            reader.Close();

                            // ======================================
                            // 2️⃣ PROCESAR CADA BLOQUEO
                            // ======================================
                            foreach (var block in listaBloqueos)
                            {
                                int idAlumno = (int)block["id_alumno"];
                                int idBlock = (int)block["id_block"];
                                DateTime feBloq = (DateTime)block["fe_bloq"];
                                DateTime feDesbloc = (DateTime)block["fe_desbloc"];

                                // 🔹 INSERTAR EN desbloqueo_al
                                string insertDesbloqueo = @"
                            INSERT INTO desbloqueo_al
                            (
                                id_alumno,
                                id_user,
                                fec_problock,
                                fec_prodesblock,
                                fe_desbloqueado,
                                descripcion_desblock,
                                ho_desbloqueado
                            )
                            VALUES
                            (
                                @id_alumno,
                                NULL,
                                @fec_problock,
                                @fec_prodesblock,
                                @fe_desbloqueado,
                                @descripcion,
                                @ho_desbloqueado
                            )";

                                SqlCommand cmdInsert = new SqlCommand(insertDesbloqueo, conn, tx);
                                cmdInsert.Parameters.AddWithValue("@id_alumno", idAlumno);
                                cmdInsert.Parameters.AddWithValue("@fec_problock", feBloq);
                                cmdInsert.Parameters.AddWithValue("@fec_prodesblock", feDesbloc);
                                cmdInsert.Parameters.AddWithValue("@fe_desbloqueado", fechaActualMX);
                                cmdInsert.Parameters.AddWithValue("@descripcion",
                                    "El alumno cumplió con su periodo de bloqueo. El sistema ha liberado el bloqueo.");
                                cmdInsert.Parameters.AddWithValue("@ho_desbloqueado", horaActual);

                                cmdInsert.ExecuteNonQuery();

                                // 🔹 ACTUALIZAR alumno → desbloquear
                                string updateAlumno = @"
                            UPDATE alumnos
                            SET block_Al = 0
                            WHERE id_alumno = @id_alumno";

                                SqlCommand cmdUpdateAlumno = new SqlCommand(updateAlumno, conn, tx);
                                cmdUpdateAlumno.Parameters.AddWithValue("@id_alumno", idAlumno);
                                cmdUpdateAlumno.ExecuteNonQuery();

                                // 🔹 MARCAR BLOQUEO COMO ACEPTADO
                                string updateBlock = @"
                            UPDATE BlockAlumnos
                            SET op_aceptada = 1
                            WHERE id_block = @id_block";

                                SqlCommand cmdUpdateBlock = new SqlCommand(updateBlock, conn, tx);
                                cmdUpdateBlock.Parameters.AddWithValue("@id_block", idBlock);
                                cmdUpdateBlock.ExecuteNonQuery();

                                desbloqueados++;
                            }

                            tx.Commit();
                        }
                        catch (Exception ex)
                        {
                            tx.Rollback();
                            return serializer.Serialize(new
                            {
                                success = false,
                                error = ex.Message
                            });
                        }
                    }
                }

                return serializer.Serialize(new
                {
                    success = true,
                    desbloqueados = desbloqueados,
                    mensaje = desbloqueados > 0
                        ? "Alumnos desbloqueados automáticamente."
                        : "No hay bloqueos vencidos."
                });
            }
            catch (Exception ex)
            {
                return serializer.Serialize(new
                {
                    success = false,
                    error = ex.Message
                });
            }
        }



        //Terminan funciones para bloqueo y desbloqueo de alumnos.

        //Funciones para asignacion de equipos a alumnos

        [WebMethod]
        public string ObtenerEquiposDisponibles(string token)
        {
            var serializer = new JavaScriptSerializer();
            var equipos = new List<Dictionary<string, object>>();

            string mensaje = "";

            // 🔐 Validación de token
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                try
                {
                    conn.Open();

                    // ==========================
                    // 🔹 EQUIPOS DISPONIBLES
                    // ==========================
                    string query = @"
                        SELECT 
                            e.id_equipo,
                            e.etq_equipo
                        FROM equipos e
                        WHERE e.id_status = 5
                        AND NOT EXISTS (
                            SELECT 1
                            FROM alumnos a
                            WHERE a.asig_eq = e.id_equipo
                        )
                    ";


                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var equipo = new Dictionary<string, object>();

                            equipo["id_equipo"] = Convert.ToInt32(reader["id_equipo"]);
                            equipo["etq_equipo"] = reader["etq_equipo"].ToString();

                            equipos.Add(equipo);
                        }
                    }
                }
                catch (Exception ex)
                {
                    return serializer.Serialize(new
                    {
                        error = ex.Message
                    });
                }
            }

            return serializer.Serialize(equipos);
        }


        


        [WebMethod]
        public string ObtenerDatosEquipoSeleccionado(
            string id_equipo,
            string token
        )
        {
            var serializer = new JavaScriptSerializer();
            var resultado = new Dictionary<string, object>();

            string mensaje = "" + id_equipo;

            // 🔐 Validación de token
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            if (string.IsNullOrWhiteSpace(id_equipo))
                return serializer.Serialize(new { error = "Falta id_equipo." });

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                try
                {
                    conn.Open();

                    string query = @"
                SELECT 
                    modelo,
                    no_serie,
                    etq_equipo
                FROM equipos
                WHERE id_equipo = @id_equipo
            ";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@id_equipo", id_equipo);

                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())

                            {
                                resultado["modelo"] = reader["modelo"].ToString();
                                resultado["no_serie"] = reader["no_serie"].ToString();
                                resultado["etq_equipo"] = reader["etq_equipo"].ToString();
                            }
                            else
                            {
                                return serializer.Serialize(new { error = "Equipo no encontrado." });
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    return serializer.Serialize(new
                    {
                        error = ex.Message
                    });
                }
            }

            return serializer.Serialize(resultado);
        }


        [WebMethod]
        public string RegistrarAsignacionEquipo(
            string id_equipo,
            string id_admin,
            string id_alumno,
            string token
        )
        {
            var serializer = new JavaScriptSerializer();

            string mensaje = "" + id_equipo + id_admin + id_alumno;

            // 🔐 Validar token
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            if (string.IsNullOrWhiteSpace(id_equipo))
                return serializer.Serialize(new { error = "Falta id_equipo." });

            if (string.IsNullOrWhiteSpace(id_admin))
                return serializer.Serialize(new { error = "Falta id_admin." });

            if (string.IsNullOrWhiteSpace(id_alumno))
                return serializer.Serialize(new { error = "Falta id_alumno." });

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                try
                {
                    conn.Open();

                    using (SqlTransaction tx = conn.BeginTransaction())
                    {
                        try
                        {
                            // ==========================
                            // 🔴 VALIDAR ÚLTIMO MOVIMIENTO REAL
                            // ==========================
                            string qUltimoMovimiento = @"
                                    SELECT TOP 1 id_tipo_actividad
                                    FROM actividadequipo
                                    WHERE id_alumno = @id_alumno
                                    ORDER BY fecha_Prestamo DESC, horaPrestamo DESC
                                ";

                            SqlCommand cmdUltimo = new SqlCommand(qUltimoMovimiento, conn, tx);
                            cmdUltimo.Parameters.AddWithValue("@id_alumno", id_alumno);

                            object ultimoMovimientoObj = cmdUltimo.ExecuteScalar();

                            if (ultimoMovimientoObj != null && Convert.ToInt32(ultimoMovimientoObj) == 4)
                            {
                                throw new Exception("El alumno debe regresar el equipo prestado, antes de asignar un equipo.");
                            }


                            // ==========================
                            // 1️⃣ ACTUALIZAR alumno.asig_eq
                            // ==========================
                            string qUpdateAlumno = @"
                        UPDATE alumnos
                        SET asig_eq = @id_equipo
                        WHERE id_alumno = @id_alumno
                    ";

                            SqlCommand cmdUpdateAlumno = new SqlCommand(qUpdateAlumno, conn, tx);
                            cmdUpdateAlumno.Parameters.AddWithValue("@id_equipo", id_equipo);
                            cmdUpdateAlumno.Parameters.AddWithValue("@id_alumno", id_alumno);

                            int filasAlumno = cmdUpdateAlumno.ExecuteNonQuery();

                            if (filasAlumno == 0)
                                throw new Exception("No se pudo actualizar el alumno.");

                            // ==========================
                            // 2️⃣ OBTENER FECHA Y HORA CDMX
                            // ==========================
                            DateTime utcNow = DateTime.UtcNow;
                            TimeZoneInfo zonaMX = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time (Mexico)");
                            DateTime fechaHoraMX = TimeZoneInfo.ConvertTimeFromUtc(utcNow, zonaMX);

                            string fechaActual = fechaHoraMX.ToString("yyyy-MM-dd");
                            string horaActual = fechaHoraMX.ToString("HH:mm:ss.fffffff");

                            // ==========================
                            // 3️⃣ INSERT actividad equipo
                            // ==========================
                            string qInsertActividad = @"
                        INSERT INTO actividadequipo
                        (
                            id_equipo,
                            id_alumno,
                            id_admin,
                            id_tipo_actividad,
                            fecha_Prestamo,
                            horaPrestamo
                        )
                        VALUES
                        (
                            @id_equipo,
                            @id_alumno,
                            @id_admin,
                            @id_tipo_actividad,
                            @fecha_Prestamo,
                            @horaPrestamo
                        )
                    ";

                            SqlCommand cmdInsert = new SqlCommand(qInsertActividad, conn, tx);
                            cmdInsert.Parameters.AddWithValue("@id_equipo", id_equipo);
                            cmdInsert.Parameters.AddWithValue("@id_alumno", id_alumno);
                            cmdInsert.Parameters.AddWithValue("@id_admin", id_admin);
                            cmdInsert.Parameters.AddWithValue("@id_tipo_actividad", 7);
                            cmdInsert.Parameters.AddWithValue("@fecha_Prestamo", fechaActual);
                            cmdInsert.Parameters.AddWithValue("@horaPrestamo", horaActual);

                            cmdInsert.ExecuteNonQuery();

                            tx.Commit();

                            return serializer.Serialize(new
                            {
                                success = true,
                                mensaje = "Equipo asignado correctamente."
                            });
                        }
                        catch (Exception exTx)
                        {
                            tx.Rollback();
                            return serializer.Serialize(new { error = exTx.Message });
                        }
                    }
                }
                catch (Exception ex)
                {
                    return serializer.Serialize(new { error = ex.Message });
                }
            }
        }


        [WebMethod]
        public string RegistrarDesasignacionEquipo(
            string id_equipo,
            string id_admin,
            string id_alumno,
            string token
        )
        {
            var serializer = new JavaScriptSerializer();

            string mensaje = "" + id_equipo + id_admin + id_alumno;

            // 🔐 Validar token
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            if (string.IsNullOrWhiteSpace(id_equipo))
                return serializer.Serialize(new { error = "Falta id_equipo." });

            if (string.IsNullOrWhiteSpace(id_admin))
                return serializer.Serialize(new { error = "Falta id_admin." });

            if (string.IsNullOrWhiteSpace(id_alumno))
                return serializer.Serialize(new { error = "Falta id_alumno." });

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                try
                {
                    conn.Open();

                    using (SqlTransaction tx = conn.BeginTransaction())
                    {
                        try
                        {
                            // ==========================
                            // 1️⃣ VALIDAR QUE EL EQUIPO COINCIDA CON asig_eq
                            // ==========================
                            string qValidar = @"
                        SELECT asig_eq
                        FROM alumnos
                        WHERE id_alumno = @id_alumno
                    ";

                            SqlCommand cmdValidar = new SqlCommand(qValidar, conn, tx);
                            cmdValidar.Parameters.AddWithValue("@id_alumno", id_alumno);

                            object result = cmdValidar.ExecuteScalar();

                            if (result == null || result == DBNull.Value)
                                throw new Exception("El alumno no tiene equipo asignado.");

                            if (result.ToString() != id_equipo)
                                throw new Exception("El equipo no coincide con el asignado actualmente.");

                            // ==========================
                            // 2️⃣ ACTUALIZAR alumno.asig_eq = NULL
                            // ==========================
                            string qUpdateAlumno = @"
                        UPDATE alumnos
                        SET asig_eq = NULL
                        WHERE id_alumno = @id_alumno
                    ";

                            SqlCommand cmdUpdateAlumno = new SqlCommand(qUpdateAlumno, conn, tx);
                            cmdUpdateAlumno.Parameters.AddWithValue("@id_alumno", id_alumno);

                            int filasAlumno = cmdUpdateAlumno.ExecuteNonQuery();

                            if (filasAlumno == 0)
                                throw new Exception("No se pudo actualizar el alumno.");

                            // ==========================
                            // 3️⃣ FECHA Y HORA CDMX
                            // ==========================
                            DateTime utcNow = DateTime.UtcNow;
                            TimeZoneInfo zonaMX = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time (Mexico)");
                            DateTime fechaHoraMX = TimeZoneInfo.ConvertTimeFromUtc(utcNow, zonaMX);

                            string fechaActual = fechaHoraMX.ToString("yyyy-MM-dd");
                            string horaActual = fechaHoraMX.ToString("HH:mm:ss.fffffff");

                            // ==========================
                            // 4️⃣ INSERT actividad (8 = Desasignado)
                            // ==========================
                            string qInsertActividad = @"
                        INSERT INTO actividadequipo
                        (
                            id_equipo,
                            id_alumno,
                            id_admin,
                            id_tipo_actividad,
                            fecha_Prestamo,
                            horaPrestamo
                        )
                        VALUES
                        (
                            @id_equipo,
                            @id_alumno,
                            @id_admin,
                            @id_tipo_actividad,
                            @fecha_Prestamo,
                            @horaPrestamo
                        )
                    ";

                            SqlCommand cmdInsert = new SqlCommand(qInsertActividad, conn, tx);
                            cmdInsert.Parameters.AddWithValue("@id_equipo", id_equipo);
                            cmdInsert.Parameters.AddWithValue("@id_alumno", id_alumno);
                            cmdInsert.Parameters.AddWithValue("@id_admin", id_admin);
                            cmdInsert.Parameters.AddWithValue("@id_tipo_actividad", 8);
                            cmdInsert.Parameters.AddWithValue("@fecha_Prestamo", fechaActual);
                            cmdInsert.Parameters.AddWithValue("@horaPrestamo", horaActual);

                            cmdInsert.ExecuteNonQuery();

                            tx.Commit();

                            return serializer.Serialize(new
                            {
                                success = true,
                                mensaje = "Equipo desasignado correctamente."
                            });
                        }
                        catch (Exception exTx)
                        {
                            tx.Rollback();
                            return serializer.Serialize(new { error = exTx.Message });
                        }
                    }
                }
                catch (Exception ex)
                {
                    return serializer.Serialize(new { error = ex.Message });
                }
            }
        }




        //Terminan funciones para asignacion de equipos a alumnos






        //FUNCIONES PARA GRAFICAS 

         /*  [WebMethod]
        public string alumnosConmasPrestamos(string token)
        {
            List<Dictionary<string, object>> resultado = new List<Dictionary<string, object>>();

            string mensaje = "";
            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }


            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();

                string query = @"
                    SELECT TOP 10
                        a.id_alumno,
                        a.matricula,
                        a.nombre,
                        COUNT(*) AS total_prestamos
                    FROM actividadequipo ae
                    JOIN alumnos a ON ae.id_alumno = a.id_alumno
                    WHERE ae.id_tipo_actividad = 4
                    GROUP BY a.id_alumno, a.matricula, a.nombre
                    ORDER BY total_prestamos DESC";

                using (SqlCommand cmd = new SqlCommand(query, conn))
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var alumno = new Dictionary<string, object>();
                        alumno["id_alumno"] = reader["id_alumno"].ToString();
                        alumno["matricula"] = reader["matricula"].ToString();
                        alumno["nombre"] = reader["nombre"].ToString();
                        alumno["total_prestamos"] = reader["total_prestamos"].ToString();
                        alumno["detalles"] = new List<Dictionary<string, object>>();
                        resultado.Add(alumno);
                    }
                }

                foreach (var alumno in resultado)
                {
                    string detalleQuery = @"
                        SELECT e.no_equipo, COUNT(*) AS cantidad
                        FROM actividadequipo ae
                        JOIN equipos e ON ae.id_equipo = e.id_equipo
                        WHERE ae.id_tipo_actividad = 4 AND ae.id_alumno = @id_alumno
                        GROUP BY e.no_equipo
                        ORDER BY cantidad DESC";

                    using (SqlCommand detalleCmd = new SqlCommand(detalleQuery, conn))
                    {
                        detalleCmd.Parameters.AddWithValue("@id_alumno", alumno["id_alumno"]);
                        using (SqlDataReader detalleReader = detalleCmd.ExecuteReader())
                        {
                            var detalles = (List<Dictionary<string, object>>)alumno["detalles"];
                            while (detalleReader.Read())
                            {
                                var detalle = new Dictionary<string, object>();
                                detalle["no_equipo"] = detalleReader["no_equipo"].ToString();
                                detalle["cantidad"] = detalleReader["cantidad"].ToString();
                                detalles.Add(detalle);
                            }
                        }
                    }
                }
            }

            return new JavaScriptSerializer().Serialize(resultado);
        }*/


       /* Historial del Alumno */

        [WebMethod]
        public string ObtenerHistorialPrestamosAlumno(string id_alumno, string token)
        {
            var serializer = new JavaScriptSerializer();

            string mensaje = "" + id_alumno;
            if (!ValidarToken(token, mensaje))
            {
                return serializer.Serialize(new { error = "Token inválido o no autorizado." });
            }

            try
            {
                if (string.IsNullOrWhiteSpace(id_alumno))
                    return serializer.Serialize(new { error = "Falta id_alumno." });

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    string query = @"
                SELECT TOP 50
                    ae.id_actEquipo,
                    ae.fecha_Prestamo,
                    ae.horaPrestamo,
                    eq.etq_equipo,
                    ad.nombre AS nombre_admin
                FROM actividadequipo ae
                INNER JOIN equipos eq ON ae.id_equipo = eq.id_equipo
                INNER JOIN administrador ad ON ae.id_admin = ad.id_admin
                WHERE ae.id_tipo_actividad = 4
                  AND ae.id_alumno = @id_alumno
                ORDER BY ae.fecha_Prestamo DESC, ae.horaPrestamo DESC
            ";

                    SqlCommand cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@id_alumno", id_alumno);

                    SqlDataReader dr = cmd.ExecuteReader();

                    List<object> lista = new List<object>();

                    while (dr.Read())
                    {
                        DateTime fecha = Convert.ToDateTime(dr["fecha_Prestamo"]);
                        TimeSpan hora = (TimeSpan)dr["horaPrestamo"];

                        lista.Add(new
                        {
                            responsable = dr["nombre_admin"].ToString(),
                            fecha = fecha.ToString("dd-MM-yyyy"),
                            hora = hora.ToString(@"hh\:mm"),
                            detalle = "Equipo: " + dr["etq_equipo"].ToString()
                        });
                    }

                    return serializer.Serialize(lista);
                }
            }
            catch (Exception ex)
            {
                return serializer.Serialize(new { error = ex.Message });
            }
        }

        [WebMethod]
        public string ObtenerHistorialDevolucionesAlumno(string id_alumno, string token)
        {
            var serializer = new JavaScriptSerializer();

            string mensaje = "" + id_alumno;
            if (!ValidarToken(token, mensaje))
            {
                return serializer.Serialize(new { error = "Token inválido o no autorizado." });
            }

            try
            {
                if (string.IsNullOrWhiteSpace(id_alumno))
                    return serializer.Serialize(new { error = "Falta id_alumno." });

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    string query = @"
                SELECT TOP 50
                    ae.id_actEquipo,
                    ae.fecha_Prestamo,
                    ae.horaPrestamo,
                    eq.etq_equipo,
                    ad.nombre AS nombre_admin
                FROM actividadequipo ae
                INNER JOIN equipos eq ON ae.id_equipo = eq.id_equipo
                INNER JOIN administrador ad ON ae.id_admin = ad.id_admin
                WHERE ae.id_tipo_actividad = 5
                  AND ae.id_alumno = @id_alumno
                ORDER BY ae.fecha_Prestamo DESC, ae.horaPrestamo DESC
            ";

                    SqlCommand cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@id_alumno", id_alumno);

                    SqlDataReader dr = cmd.ExecuteReader();

                    List<object> lista = new List<object>();

                    while (dr.Read())
                    {
                        DateTime fecha = Convert.ToDateTime(dr["fecha_Prestamo"]);
                        TimeSpan hora = (TimeSpan)dr["horaPrestamo"];

                        lista.Add(new
                        {
                            responsable = dr["nombre_admin"].ToString(),
                            fecha = fecha.ToString("dd-MM-yyyy"),
                            hora = hora.ToString(@"hh\:mm"),
                            detalle = "Equipo devuelto: " + dr["etq_equipo"].ToString()
                        });
                    }

                    return serializer.Serialize(lista);
                }
            }
            catch (Exception ex)
            {
                return serializer.Serialize(new { error = ex.Message });
            }
        }


        [WebMethod]
        public string ObtenerHistorialBloqueosAlumno(string id_alumno, string token)
        {
            var serializer = new JavaScriptSerializer();

            string mensaje = "" + id_alumno;
            if (!ValidarToken(token, mensaje))
            {
                return serializer.Serialize(new { error = "Token inválido o no autorizado." });
            }

            try
            {
                if (string.IsNullOrWhiteSpace(id_alumno))
                    return serializer.Serialize(new { error = "Falta id_alumno." });

                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    string query = @"
                SELECT TOP 50
                    b.id_block,
                    b.fe_bloq,
                    b.fe_desbloc,
                    b.ho_block,
                    b.day_block,
                    b.descrip_block,
                    b.op_aceptada,
                    ad.nombre AS nombre_admin,

                    (
                        SELECT TOP 1 eq.etq_equipo
                        FROM actividadequipo ae
                        INNER JOIN equipos eq ON ae.id_equipo = eq.id_equipo
                        WHERE ae.id_alumno = b.id_alumno
                          AND ae.fecha_Prestamo <= b.fe_bloq
                        ORDER BY ae.fecha_Prestamo DESC, ae.horaPrestamo DESC
                    ) AS ultimo_equipo

                FROM BlockAlumnos b
                INNER JOIN administrador ad ON b.id_user = ad.id_admin
                WHERE b.id_alumno = @id_alumno
                ORDER BY b.fe_bloq DESC, b.ho_block DESC
            ";

                    SqlCommand cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@id_alumno", id_alumno);

                    SqlDataReader dr = cmd.ExecuteReader();

                    List<object> lista = new List<object>();

                    while (dr.Read())
                    {
                        DateTime feBloq = Convert.ToDateTime(dr["fe_bloq"]);
                        DateTime feDesbloc = Convert.ToDateTime(dr["fe_desbloc"]);
                        TimeSpan hoBlock = (TimeSpan)dr["ho_block"];

                        int diasBloqueado = Convert.ToInt32(dr["day_block"]);
                        int opAceptadaInt = Convert.ToInt32(dr["op_aceptada"]); // 0/1 en SQL
                        bool bloqueoActivo = (opAceptadaInt == 0);

                        // ✅ días faltantes (solo si está activo)
                        int diasFaltantes = 0;
                        if (bloqueoActivo)
                        {
                            DateTime hoy = DateTime.Today;
                            diasFaltantes = (int)Math.Ceiling((feDesbloc.Date - hoy).TotalDays);
                            if (diasFaltantes < 0) diasFaltantes = 0;
                        }

                        string ultimoEquipo = dr["ultimo_equipo"] != DBNull.Value
                            ? dr["ultimo_equipo"].ToString()
                            : "";

                        lista.Add(new
                        {
                            // para tabla principal
                            responsable = dr["nombre_admin"].ToString(),
                            fecha = feBloq.ToString("dd-MM-yyyy"),
                            hora = hoBlock.ToString(@"hh\:mm"),

                            // para modal/btn detalles (campos separados)
                            motivo = dr["descrip_block"].ToString(),
                            dias_bloqueado = diasBloqueado,
                            dias_faltantes = diasFaltantes,
                            fecha_desbloqueo_programada = feDesbloc.ToString("dd-MM-yyyy"),
                            ultimo_equipo = ultimoEquipo,
                            bloqueo_activo = bloqueoActivo,

                            // campo original por si lo ocupas tal cual
                            op_aceptada = opAceptadaInt
                        });
                    }

                    return serializer.Serialize(lista);
                }
            }
            catch (Exception ex)
            {
                return serializer.Serialize(new { error = ex.Message });
            }
        }




        [WebMethod]
        public string ObtenerHistorialDesbloqueosAlumno(string id_alumno, string token)
        {
            var serializer = new JavaScriptSerializer();


            string mensaje = "" + id_alumno;
            if (!ValidarToken(token, mensaje))
            {
                return serializer.Serialize(new { error = "Token inválido o no autorizado." });
            }


            try
            {
                if (string.IsNullOrWhiteSpace(id_alumno))
                    return serializer.Serialize(new { error = "Falta id_alumno." });


                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();


                    string query = @"
                SELECT TOP 50
                    d.id_desblo,
                    d.fec_problock,
                    d.fec_prodesblock,
                    d.fe_desbloqueado,
                    d.ho_desbloqueado,
                    d.descripcion_desblock,
                    ad.nombre AS nombre_admin
                FROM desbloqueo_al d
                LEFT JOIN administrador ad ON d.id_user = ad.id_admin
                WHERE d.id_alumno = @id_alumno
                ORDER BY d.fe_desbloqueado DESC, d.ho_desbloqueado DESC
            ";


                    SqlCommand cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@id_alumno", id_alumno);


                    SqlDataReader dr = cmd.ExecuteReader();


                    List<object> lista = new List<object>();


                    while (dr.Read())
                    {
                        DateTime fecProBlock = Convert.ToDateTime(dr["fec_problock"]);
                        DateTime fecProDesblock = Convert.ToDateTime(dr["fec_prodesblock"]);
                        DateTime feDesbloqueado = Convert.ToDateTime(dr["fe_desbloqueado"]);
                        TimeSpan hoDesbloqueado = (TimeSpan)dr["ho_desbloqueado"];


                        lista.Add(new
                        {
                            // para tabla principal
                            responsable = dr["nombre_admin"] == DBNull.Value
    ? "Sistema"
    : dr["nombre_admin"].ToString(),
                            fecha = feDesbloqueado.ToString("dd-MM-yyyy"),
                            hora = hoDesbloqueado.ToString(@"hh\:mm"),


                            // para modal/btn detalles (campos separados)
                            fecha_bloqueo = fecProBlock.ToString("dd-MM-yyyy"),
                            fecha_desbloqueo_programada = fecProDesblock.ToString("dd-MM-yyyy"),
                            fecha_desbloqueado = feDesbloqueado.ToString("dd-MM-yyyy"),
                            motivo = dr["descripcion_desblock"].ToString()
                        });
                    }


                    return serializer.Serialize(lista);
                }
            }
            catch (Exception ex)
            {
                return serializer.Serialize(new { error = ex.Message });
            }
        }


        
        [WebMethod]
        public string ObtenerDatosUsuario(string Nombre, string Correo, string ImagenUrl, string UsuarioAutenticado, string token)
        {
            var datos = new Dictionary<string, string>();

            string mensaje = "" + Nombre + Correo + ImagenUrl + UsuarioAutenticado;

            if (!ValidarToken(token, mensaje))
            {
                return "error = Token inválido o no autorizado.";
            }

            if ("UsuarioAutenticado" != null)
            {
                datos.Add("Nombre", Nombre != null ? Nombre : "");
                datos.Add("Correo", Correo != null ? Correo : "");
                datos.Add("ImagenUrl", ImagenUrl != null ? ImagenUrl : "");

                // Obtenemos el correo desde sesión
                string correo = Correo != null ? Correo : "";

                // Si hay correo, buscamos el id_admin correspondiente
                if (!string.IsNullOrEmpty(correo))
                {
                    using (SqlConnection conn = new SqlConnection(connectionString))
                    {
                        try
                        {
                            conn.Open();
                            string query = "SELECT id_admin FROM administrador WHERE correo = @correo";
                            SqlCommand cmd = new SqlCommand(query, conn);
                            cmd.Parameters.AddWithValue("@correo", correo);

                            object idAdmin = cmd.ExecuteScalar();
                            datos.Add("IdAdmin", idAdmin != null ? idAdmin.ToString() : "");
                        }
                        catch (Exception ex)
                        {
                            datos.Add("ErrorIdAdmin", ex.Message); // En caso de error, se devuelve mensaje de error
                        }
                    }
                }
            }

            //return datos;
            return new JavaScriptSerializer().Serialize(datos);
        }


           [WebMethod]
        private bool EsCorreoAutorizado(string correo, string token)
        {
            string mensaje = "" + correo;
            if (!ValidarToken(token, mensaje))
            {
                return false;
            }

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                try
                {
                    conn.Open();
                    string query = "SELECT COUNT(1) FROM administrador WHERE correo = @correo";
                    SqlCommand cmd = new SqlCommand(query, conn);
                    cmd.Parameters.AddWithValue("@correo", correo);
                    int count = Convert.ToInt32(cmd.ExecuteScalar());
                    return count > 0;
                }
                catch
                {
                    return false;
                }
            }
        }


        // 🔥 NECESARIO PARA QUE OBTENER EQUIPOS FUNCIONE
        private bool ValidarToken(string tokenRecibido, string mensaje)
        {
            using (var hmac = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes("Julio_PrestamoEq")))
            {
                byte[] hash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(mensaje));
                string tokenCalculado = Convert.ToBase64String(hash);
                return tokenRecibido == tokenCalculado;
            }
        }







    }
}
