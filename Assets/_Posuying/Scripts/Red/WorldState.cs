using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Fotografia completa de la partida, convertida a bytes para poder mandarsela
// al nuevo host cuando el anterior se cae.
//
// Formato:
//   version
//   jugadores:  id, vida, huecos de inventario (idItem, cantidad), marcador
//   enemigos:   prefab, posicion, giro, vida, vida maxima
//   recogibles: identificador del objeto de escena, recogido si/no
//   partida:    si se estaba jugando, vidas, avance, mision y mapa del Arcade
//   suelo:      lo que hay tirado (mochilas, botiquines, municion) y su contenido
public class WorldState
{
    public const int Version = 8;

    // Lo que no pertenece a nadie en concreto: vidas, avance y mision
    public class MatchState
    {
        public bool valid;
        public bool enJuego;             // false: aun estaban en la sala de espera
        public float segundosJugados;

        // Arcade. El mapa dice ademas de donde son los enemigos y lo que hay en el suelo
        public long mapaArcade;          // semilla y nivel (ModoArcade.MapaActual); 0 = Historia
        public int faseArcade;
        public int llavesArcade;         // un bit por llave cogida
        public bool botinArcade;
        public float faltaParaAbrir;

        // El chat de Twitch: canal (vacio = no participa), tono y lo que puede hacer
        public string twitchCanal = "";
        public byte twitchTono, twitchPuede;

        public int lives;
        public int tercio = 1;
        public int faseBomba;            // FaseBomba como entero
        public bool bombaEnSuelo;        // se le cayo a alguien (o la llevaba al migrar)
        public Vector3 bombaPosicion;
        public float segundosParaExplotar;
    }

    public MatchState match = new MatchState();

    public class PlayerState
    {
        public string persistentId;
        public float health;
        public Vector3 posicion;
        public int bajas, caidas, reanimaciones;
        public List<Vector2Int> slots = new List<Vector2Int>();   // x = idItem, y = cantidad
    }

    public class EnemyState
    {
        public int prefabIndex;
        public Vector3 position;
        public float yaw;
        public float health;
        public float maxHealth;
        public bool vigilante;           // guarda un sitio y aun no se ha enterado de nadie
        public Vector3 puesto;           // el sitio que guarda
        public string nombre = "";       // el de alguien del chat de Twitch
    }

    public class PickupState
    {
        public uint sceneObjectId;
        public bool taken;
    }

    public class SueloState
    {
        public int tipo;                 // TipoSoltado como entero
        public Vector3 posicion;
        public float cantidad;
        public int unidades;
        public float municion, cartuchos;    // balas y cartuchos dentro de una mochila
        public int visible = -1;
        public string nombre = "";
        public bool fijo;                // no desaparece con el tiempo
        public List<Vector2Int> objetos = new List<Vector2Int>();
    }

    public List<SueloState> suelo = new List<SueloState>();
    public List<PlayerState> players = new List<PlayerState>();
    public List<EnemyState> enemies = new List<EnemyState>();
    public List<PickupState> pickups = new List<PickupState>();

    public byte[] ToBytes()
    {
        using (var stream = new MemoryStream())
        using (var w = new BinaryWriter(stream))
        {
            w.Write(Version);

            w.Write(players.Count);
            foreach (var p in players)
            {
                w.Write(p.persistentId ?? "");
                w.Write(p.health);
                w.Write(p.posicion.x); w.Write(p.posicion.y); w.Write(p.posicion.z);
                w.Write(p.bajas); w.Write(p.caidas); w.Write(p.reanimaciones);
                w.Write(p.slots.Count);
                foreach (var s in p.slots)
                {
                    w.Write(s.x);
                    w.Write(s.y);
                }
            }

            w.Write(enemies.Count);
            foreach (var e in enemies)
            {
                w.Write(e.prefabIndex);
                w.Write(e.position.x); w.Write(e.position.y); w.Write(e.position.z);
                w.Write(e.yaw);
                w.Write(e.health);
                w.Write(e.maxHealth);
                w.Write(e.vigilante);
                w.Write(e.puesto.x); w.Write(e.puesto.y); w.Write(e.puesto.z);
                w.Write(e.nombre ?? "");
            }

            w.Write(pickups.Count);
            foreach (var k in pickups)
            {
                w.Write(k.sceneObjectId);
                w.Write(k.taken);
            }

            w.Write(match.valid);
            w.Write(match.enJuego);
            w.Write(match.segundosJugados);
            w.Write(match.mapaArcade);
            w.Write(match.faseArcade);
            w.Write(match.llavesArcade);
            w.Write(match.botinArcade);
            w.Write(match.faltaParaAbrir);
            w.Write(match.twitchCanal ?? "");
            w.Write(match.twitchTono);
            w.Write(match.twitchPuede);
            w.Write(match.lives);
            w.Write(match.tercio);
            w.Write(match.faseBomba);
            w.Write(match.bombaEnSuelo);
            w.Write(match.bombaPosicion.x); w.Write(match.bombaPosicion.y); w.Write(match.bombaPosicion.z);
            w.Write(match.segundosParaExplotar);

            w.Write(suelo.Count);
            foreach (var s in suelo)
            {
                w.Write(s.tipo);
                w.Write(s.posicion.x); w.Write(s.posicion.y); w.Write(s.posicion.z);
                w.Write(s.cantidad);
                w.Write(s.unidades);
                w.Write(s.municion);
                w.Write(s.cartuchos);
                w.Write(s.visible);
                w.Write(s.nombre ?? "");
                w.Write(s.fijo);
                w.Write(s.objetos.Count);
                foreach (var o in s.objetos) { w.Write(o.x); w.Write(o.y); }
            }

            w.Flush();
            return stream.ToArray();
        }
    }

    public static WorldState FromBytes(byte[] data)
    {
        var state = new WorldState();
        if (data == null || data.Length == 0) return state;

        try
        {
            using (var stream = new MemoryStream(data))
            using (var r = new BinaryReader(stream))
            {
                int version = r.ReadInt32();
                if (version != Version)
                {
                    Debug.LogWarning("Estado de partida de otra version (" + version +
                                     "): se ignora para no corromper nada.");
                    return state;
                }

                int playerCount = r.ReadInt32();
                for (int i = 0; i < playerCount; i++)
                {
                    var p = new PlayerState
                    {
                        persistentId = r.ReadString(),
                        health = r.ReadSingle(),
                        posicion = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        bajas = r.ReadInt32(),
                        caidas = r.ReadInt32(),
                        reanimaciones = r.ReadInt32()
                    };

                    int slotCount = r.ReadInt32();
                    for (int s = 0; s < slotCount; s++)
                        p.slots.Add(new Vector2Int(r.ReadInt32(), r.ReadInt32()));

                    state.players.Add(p);
                }

                int enemyCount = r.ReadInt32();
                for (int i = 0; i < enemyCount; i++)
                {
                    state.enemies.Add(new EnemyState
                    {
                        prefabIndex = r.ReadInt32(),
                        position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        yaw = r.ReadSingle(),
                        health = r.ReadSingle(),
                        maxHealth = r.ReadSingle(),
                        vigilante = r.ReadBoolean(),
                        puesto = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        nombre = r.ReadString()
                    });
                }

                int pickupCount = r.ReadInt32();
                for (int i = 0; i < pickupCount; i++)
                {
                    state.pickups.Add(new PickupState
                    {
                        sceneObjectId = r.ReadUInt32(),
                        taken = r.ReadBoolean()
                    });
                }

                state.match.valid = r.ReadBoolean();
                state.match.enJuego = r.ReadBoolean();
                state.match.segundosJugados = r.ReadSingle();
                state.match.mapaArcade = r.ReadInt64();
                state.match.faseArcade = r.ReadInt32();
                state.match.llavesArcade = r.ReadInt32();
                state.match.botinArcade = r.ReadBoolean();
                state.match.faltaParaAbrir = r.ReadSingle();
                state.match.twitchCanal = r.ReadString();
                state.match.twitchTono = r.ReadByte();
                state.match.twitchPuede = r.ReadByte();
                state.match.lives = r.ReadInt32();
                state.match.tercio = r.ReadInt32();
                state.match.faseBomba = r.ReadInt32();
                state.match.bombaEnSuelo = r.ReadBoolean();
                state.match.bombaPosicion = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                state.match.segundosParaExplotar = r.ReadSingle();

                int sueloCount = r.ReadInt32();
                for (int i = 0; i < sueloCount; i++)
                {
                    var s = new SueloState
                    {
                        tipo = r.ReadInt32(),
                        posicion = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        cantidad = r.ReadSingle(),
                        unidades = r.ReadInt32(),
                        municion = r.ReadSingle(),
                        cartuchos = r.ReadSingle(),
                        visible = r.ReadInt32(),
                        nombre = r.ReadString(),
                        fijo = r.ReadBoolean()
                    };
                    int n = r.ReadInt32();
                    for (int k = 0; k < n; k++) s.objetos.Add(new Vector2Int(r.ReadInt32(), r.ReadInt32()));
                    state.suelo.Add(s);
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("No se pudo leer el estado de la partida: " + e.Message);
        }

        return state;
    }
}
