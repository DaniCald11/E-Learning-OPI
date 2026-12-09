import { useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import { Button } from "@mui/material";
import { Icon } from "../components/Icon";

const formats = [
  { type: "IndividualCourse", title: "Cursos", detail: "Una materia a la vez." },
  { type: "Workshop", title: "Talleres", detail: "Cursos en secuencia, con práctica y evaluación." },
  { type: "CertificationProgram", title: "Certificaciones", detail: "Programas de formación profesional." },
];

export function HomePage() {
  const navigate = useNavigate();
  const [term, setTerm] = useState("");
  function search(event: FormEvent) {
    event.preventDefault();
    navigate(term.trim() ? "/catalogo?" + new URLSearchParams({ q: term.trim() }) : "/catalogo");
  }
  return (
    <section className="school-home">
      <div className="school-intro">
        <div className="school-intro-copy">
          <h1>Escuela<br/><em>inmobiliaria.</em></h1>
          <p>Cursos y talleres en línea para quienes trabajan con propiedades.</p>
          <form role="search" className="school-search" onSubmit={search}>
            <input type="search" aria-label="Buscar en el catálogo" placeholder="¿Qué quieres aprender?" value={term} onChange={event => setTerm(event.target.value)} />
            <Button type="submit" variant="contained">Buscar</Button>
          </form>
        </div>
        <img className="school-photo" src="/images/interior.webp" alt="" fetchPriority="high" />
      </div>
      <section className="school-formats">
        <header><h2>Explora el catálogo</h2><Link to="/catalogo">Ver todo <Icon size={16}/></Link></header>
        <div>{formats.map(f => <Link key={f.type} className="format-link" to={"/catalogo?tipo=" + f.type}>
          <h3>{f.title}</h3><p>{f.detail}</p><Icon name="diagonal" size={18}/>
        </Link>)}</div>
      </section>
    </section>
  );
}
