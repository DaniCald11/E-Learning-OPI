import { Alert, Button, CircularProgress } from "@mui/material";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { Link, useParams, useSearchParams } from "react-router-dom";
import { api, errorMessage, mutate } from "../services/api";
import "./classroom.css";

type Material = {
  id: string;
  name: string;
  contentType: string;
  complete: boolean;
  position: number;
  stream: boolean;
};
type Lesson = {
  id: string;
  title: string;
  complete: boolean;
  materials: Material[];
};
type Progress = {
  courseVersionId: string;
  title: string;
  hasQuiz: boolean;
  quizReady: boolean;
  best: number | null;
  attempts: number;
  topics: {
    id: string;
    title: string;
    modules: { id: string; title: string; lessons: Lesson[] }[];
  }[];
};
type Quiz = {
  title: string;
  questions: {
    id: string;
    prompt: string;
    options: { id: string; text: string }[];
  }[];
};

function Resource({
  file,
  lesson,
  course,
  version,
  refresh,
}: {
  version: string;
  file: Material;
  lesson: string;
  course: string;
  refresh: () => Promise<void>;
}) {
  const url =
    "/api/v1/student/media/" +
    file.id +
    "/access?courseId=" +
    course +
    "&version=" +
    version;
  const [error, setError] = useState("");
  const videoRef = useRef<HTMLVideoElement>(null);
  useEffect(() => {
    if (!file.stream || !videoRef.current) return;
    const video = videoRef.current;
    let disposed = false;
    let destroy: (() => void) | undefined;
    async function load() {
      const { data } = await api.get<{ url: string }>(
        url.replace("/api/v1", ""),
      );
      if (disposed) return;
      if (video.canPlayType("application/vnd.apple.mpegurl")) {
        video.src = data.url;
        return;
      }
      const { default: Hls } = await import("hls.js");
      if (disposed) return;
      const player = new Hls();
      destroy = () => player.destroy();
      player.loadSource(data.url);
      player.attachMedia(video);
    }
    void load().catch((e) => {
      if (!disposed) setError(errorMessage(e));
    });
    return () => {
      disposed = true;
      destroy?.();
    };
  }, [file.stream, url]);
  const checkpoint = useRef(file.position);
  const queue = useRef(Promise.resolve());
  function save(event: string, position = 0) {
    queue.current = queue.current
      .then(async () => {
        await mutate("/student/lessons/" + lesson + "/" + event, {
          courseId: course,
          version,
          mediaId: file.id,
          position,
        });
        setError("");
        if (event !== "position") await refresh();
      })
      .catch((e) => setError(errorMessage(e)));
  }
  return (
    <section className="class-material">
      {file.contentType.startsWith("video/") ? (
        <video
          ref={videoRef}
          controls
          preload="metadata"
          src={file.stream ? undefined : url}
          aria-label={file.name}
          onLoadedMetadata={(e) => {
            if (!file.complete) e.currentTarget.currentTime = file.position;
          }}
          onTimeUpdate={(e) => {
            const pos = e.currentTarget.currentTime;
            if (Math.abs(pos - checkpoint.current) >= 5) {
              checkpoint.current = pos;
              save("position", pos);
            }
          }}
          onPause={(e) => {
            if (!e.currentTarget.ended)
              save("position", e.currentTarget.currentTime);
          }}
          onEnded={(e) => save("video-ended", e.currentTarget.currentTime)}
        />
      ) : (
        <>
          <p>
            <a href={url} target="_blank" rel="noreferrer">
              Abrir {file.name}
            </a>
          </p>
          <Button
            variant="outlined"
            disabled={file.complete}
            onClick={() => save("complete")}
          >
            {file.complete ? "Consultado" : "Marcar como consultado"}
          </Button>
          {file.contentType === "application/pdf" ? (
            <iframe title={file.name} src={url} />
          ) : (
            file.contentType.startsWith("image/") && (
              <img src={url} alt={file.name} />
            )
          )}
        </>
      )}
      {error && <Alert severity="error">{error}</Alert>}
    </section>
  );
}

function Assessment({
  id,
  version,
  refresh,
}: {
  version: string;
  id: string;
  refresh: () => Promise<void>;
}) {
  const quiz = useQuery({
    queryKey: ["quiz", id, version],
    queryFn: async () =>
      (
        await api.get<Quiz>("/student/courses/" + id + "/quiz", {
          params: { version },
        })
      ).data,
  });
  const [answers, setAnswers] = useState<Record<string, string>>({});
  const [attempt, setAttempt] = useState("");
  const [score, setScore] = useState<number>();
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  async function submit() {
    setBusy(true);
    try {
      const key =
        attempt ||
        (
          await mutate(
            "/student/courses/" + id + "/quiz/attempts?version=" + version,
          )
        ).data.id;
      setAttempt(key);
      const response = await mutate(
        "/student/quiz-attempts/" + key + "/submit",
        answers,
      );
      setScore(response.data.score);
      setError("");
      await refresh();
    } catch (e) {
      setError(errorMessage(e));
    } finally {
      setBusy(false);
    }
  }
  if (!quiz.data)
    return quiz.isError ? (
      <Alert severity="error">{errorMessage(quiz.error)}</Alert>
    ) : (
      <CircularProgress />
    );
  return (
    <section>
      <h2>{quiz.data.title}</h2>
      {score !== undefined ? (
        <>
          <p role="status">Tu calificación: {score}/100</p>
          <Button
            onClick={() => {
              setAttempt("");
              setScore(undefined);
              setAnswers({});
            }}
          >
            Volver a intentar
          </Button>
        </>
      ) : (
        <form
          onSubmit={(e) => {
            e.preventDefault();
            void submit();
          }}
        >
          {quiz.data.questions.map((q) => (
            <fieldset key={q.id}>
              <legend>{q.prompt}</legend>
              {q.options.map((o) => (
                <label key={o.id}>
                  <input
                    type="radio"
                    required
                    name={q.id}
                    value={o.id}
                    checked={answers[q.id] === o.id}
                    onChange={() => setAnswers({ ...answers, [q.id]: o.id })}
                  />{" "}
                  {o.text}
                </label>
              ))}
            </fieldset>
          ))}
          <Button type="submit" disabled={busy} variant="contained">
            Enviar respuestas
          </Button>
        </form>
      )}
      {error && <Alert severity="error">{error}</Alert>}
    </section>
  );
}

export function AcquiredCoursePage() {
  const { id } = useParams();
  const [params, select] = useSearchParams();
  const version = params.get("version");
  const cache = useQueryClient();
  const query = useQuery({
    queryKey: ["learning", id, version],
    queryFn: async () =>
      (
        await api.get<Progress>("/student/courses/" + id + "/progress", {
          params: { version },
        })
      ).data,
  });
  async function refresh() {
    await Promise.all([
      query.refetch(),
      cache.invalidateQueries({ queryKey: ["acquired-courses"] }),
      cache.invalidateQueries({ queryKey: ["formation-progress"] }),
    ]);
  }
  if (!query.data || !id)
    return query.isError ? (
      <Alert severity="error">{errorMessage(query.error)}</Alert>
    ) : (
      <CircularProgress />
    );
  const data = query.data;
  const lessons = data.topics.flatMap((t) =>
    t.modules.flatMap((m) => m.lessons),
  );
  const selected = params.get("leccion");
  const quiz = selected === "cuestionario" && data.quizReady && data.hasQuiz;
  const current = lessons.find((l) => l.id === selected) ?? lessons[0];
  return (
    <section className="catalog-page student-panel classroom">
      <Link to="/alumno/mis-formaciones">← Mis formaciones</Link>
      <h1>{data.title}</h1>
      <Link to="/alumno/documentos">Mis diplomas y certificados</Link>
      <p>
        {lessons.filter((l) => l.complete).length} de {lessons.length} lecciones
        completadas
      </p>
      <div className="class-layout">
        <nav aria-label="Temario">
          {data.topics.map((t) => (
            <section key={t.id}>
              <h2>{t.title}</h2>
              {t.modules.map((m) => (
                <div key={m.id}>
                  <h3>{m.title}</h3>
                  {m.lessons.map((l) => (
                    <button
                      key={l.id}
                      aria-current={
                        !quiz && current?.id === l.id ? "page" : undefined
                      }
                      onClick={() =>
                        select({ version: data.courseVersionId, leccion: l.id })
                      }
                    >
                      {l.complete ? "✓ " : ""}
                      {l.title}
                    </button>
                  ))}
                </div>
              ))}
            </section>
          ))}
          {data.hasQuiz && (
            <>
              <button
                disabled={!data.quizReady}
                aria-current={quiz ? "page" : undefined}
                onClick={() =>
                  select({
                    version: data.courseVersionId,
                    leccion: "cuestionario",
                  })
                }
              >
                Cuestionario
              </button>
              {!data.quizReady && (
                <p>Termina los videos obligatorios para abrirlo.</p>
              )}
              {data.best !== null && (
                <p>
                  Mejor calificación: {data.best}/100 · Intentos:{" "}
                  {data.attempts}
                </p>
              )}
            </>
          )}
        </nav>
        <main>
          {quiz ? (
            <Assessment
              key={data.courseVersionId}
              id={id}
              version={data.courseVersionId}
              refresh={refresh}
            />
          ) : (
            current && (
              <>
                <h2>{current.title}</h2>
                {current.materials.map((f) => (
                  <Resource
                    key={current.id + f.id}
                    file={f}
                    lesson={current.id}
                    course={id}
                    version={data.courseVersionId}
                    refresh={refresh}
                  />
                ))}
              </>
            )
          )}
        </main>
      </div>
    </section>
  );
}
